// proxy.js
// Skinport saleFeed → .NET backend forwarder (mapped to backend DTO)
// Node 18+ recommended

const express = require('express');
const { io } = require('socket.io-client');
const parser = require('socket.io-msgpack-parser');

// Fallback fetch for Node <18
const fetch = globalThis.fetch ?? ((...args) =>
  import('node-fetch').then(({ default: f }) => f(...args)));

// --- ENV ---
const DEST = process.env.DEST || 'http://127.0.0.1:5000/skinport';
const CURRENCY = process.env.CURRENCY || 'GBP'; // requested currency for feed
const APPID = Number(process.env.APPID || 730);
const LOCALE = process.env.LOCALE || 'en';
const PORT = Number(process.env.PORT || 5054);
const PRICE_IS_CENTS = process.env.PRICE_IS_CENTS !== 'false'; // domyślnie: true

// --- Helpers ---
function centsToUnit(x) {
  return typeof x === 'number' && Number.isFinite(x) ? x / 100 : null;
}

function toUnit(x) {
  if (typeof x !== 'number' || !Number.isFinite(x)) return null;
    if (!PRICE_IS_CENTS) return x;
   // heurystyka anty-podwójnego dzielenia: jeżeli wygląda jak jednostki (np. 123.45),
   // nie dziel ponownie. Zakładamy: realne ceny CS2 rzadko < 10 GBP.
   if (x < 10 && x > 0 && x !== Math.trunc(x)) return x;
   return x / 100;
   // jeśli źródło mówi, że NIE centy → zwróć bez zmian
}
 



// --- Express (health) ---
const app = express();
let socket; // forward ref
app.get('/health', (_, res) =>
  res.json({ status: 'ok', connected: !!(socket && socket.connected) })
);
app.listen(PORT, () =>
  console.log(`[proxy] listening on http://127.0.0.1:${PORT}`)
);

// --- Socket.io → Skinport ---
socket = io('wss://skinport.com', {
  transports: ['websocket'],
  parser,
  reconnection: true,
  reconnectionAttempts: Infinity,
  reconnectionDelay: 2000,
  reconnectionDelayMax: 10000,
});

socket.on('connect', () => {
  console.log('[proxy] connected to Skinport, joining saleFeed…');
  // As per docs: appid, currency, locale
  socket.emit('saleFeedJoin', { currency: CURRENCY, locale: LOCALE, appid: APPID });
});

socket.on('connect_error', (err) =>
  console.error('[proxy] connect_error:', err?.message || err)
);
socket.on('error', (err) =>
  console.error('[proxy] error:', err)
);

// --- saleFeed handler (map to backend DTO) ---
socket.on('saleFeed', async (payload) => {
  try {
    if (!payload?.sales?.length) return;

    // Log one raw sample (debug)
    if (!global.__loggedOne) {
      global.__loggedOne = true;
      console.log('[proxy] RAW SAMPLE:', JSON.stringify(payload.sales[0], null, 2));
    }

    const feedCurrency = payload.currency || CURRENCY;

    const mapped = {
      currency: feedCurrency,
      appId: payload.appid ?? APPID,
      sales: payload.sales.map((s) => {
        // Names according to docs
        const name =
          s.marketName ?? s.marketHashName ?? s.name ?? '';

        // Optional skip: containers/cases (możesz usunąć jeśli chcesz wszystko)
        const lower = name.toLowerCase();
        if (lower.includes('case') || lower.includes('capsule')) return null;

        // Prices (cents → units)
       const price  = toUnit(s.salePrice);
       const median = toUnit(s.suggestedPrice); 

        // Wear & float as per docs
        const wearText = s.exterior || null;               // "Factory New", "Minimal Wear", ...
        const floatVal = (typeof s.wear === 'number') ? s.wear : null; // 0.0–1.0

        // Build full URL from slug
        const fullUrl = s.url ? `https://skinport.com/item/${s.url}` : null;

        const out = {
          name: s.marketHashName || s.marketName || s.title || s.name,
          marketHashName: s.marketHashName ?? null,
          rarity: s.rarity || null,
          nameColor: s.rarityColor || null,
          wear: wearText,
          float: floatVal,
          price: { amount: price, currency: s.currency || currencyFromQuery },
          median: { amount: median, currency: s.currency || currencyFromQuery },
          url: fullUrl
        };

        // If price still null, dump once per item name (diagnostic)
        if (out.price === null) {
          if (!global.__missingPrice) global.__missingPrice = new Set();
          if (!global.__missingPrice.has(name)) {
            global.__missingPrice.add(name);
            console.log('[proxy][NO PRICE] name=', name, 'raw keys=', Object.keys(s));
          }
        }

        return out;
      }).filter(Boolean)
    };

    if (!mapped.sales.length) return;

    const resp = await fetch(DEST, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(mapped),
    });

    const text = await resp.text();
    console.log(`[proxy] → ${DEST} status ${resp.status} body=${text}`);
  } catch (err) {
    console.error('[proxy] forward error:', err?.message || err);
  }
});
