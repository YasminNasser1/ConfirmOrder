process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';

const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const express = require('express');
const QRCode = require('qrcode');
const pino = require('pino');
const {
  default: makeWASocket,
  useMultiFileAuthState,
  DisconnectReason,
  fetchLatestBaileysVersion,
  decryptPollVote,
  jidNormalizedUser,
  normalizeMessageContent
} = require('@whiskeysockets/baileys');

const PORT = process.env.PORT || 3005;
const DEFAULT_TENANT_ID = 'default';
const MAX_STORED_POLLS = 200;
const MAX_SENT_MESSAGES_CACHE = 500;
const RECONNECT_DELAY_MS = 2500;

const API_INBOUND_URL = process.env.CONFIRMORDER_INBOUND_URL || 'http://localhost:5276/api/whatsapp/baileys-inbound';
const BASE_AUTH_DIR = path.join(__dirname, 'auth_info');
const LID_MAP_FILE = path.join(BASE_AUTH_DIR, 'lid-map.json');
const POLLS_FILE = path.join(BASE_AUTH_DIR, 'polls.json');
const GATEWAY_LOG_FILE = path.join(__dirname, 'gateway.log');

function writeLog(level, message) {
  const line = `[${new Date().toISOString()}] [${level}] ${message}`;
  if (level === 'ERROR') console.error(line);
  else if (level === 'WARN') console.warn(line);
  else console.log(line);
  try {
    fs.appendFileSync(GATEWAY_LOG_FILE, line + '\n');
  } catch { }
}

const ConnectionState = Object.freeze({
  INITIALIZING: 'initializing',
  WAITING_FOR_QR: 'waiting_for_qr',
  CONNECTED: 'connected',
  DISCONNECTED: 'disconnected'
});

process.on('unhandledRejection', (reason) => {
  writeLog('ERROR', `[Gateway] Unhandled Rejection: ${reason?.stack || reason?.message || reason}`);
});

process.on('uncaughtException', (err) => {
  writeLog('ERROR', `[Gateway] Uncaught Exception: ${err?.stack || err?.message || err}`);
});

const app = express();
app.use(express.json());
app.use((req, res, next) => {
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Methods', 'GET, POST, OPTIONS');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type');
  if (req.method === 'OPTIONS') return res.sendStatus(200);
  next();
});

const sessions = new Map();
const sentMessagesStore = new Map();
const botSentMessageIds = new Set();
let lidToPhone = loadJsonFile(LID_MAP_FILE, {});
let pollStore = loadJsonFile(POLLS_FILE, {});
let lastOutboundPhone = null;

function cacheSentMessage(msg) {
  if (!msg?.key?.id) return;
  botSentMessageIds.add(msg.key.id);
  if (msg.message) {
    sentMessagesStore.set(msg.key.id, msg.message);
  }
  if (sentMessagesStore.size > MAX_SENT_MESSAGES_CACHE) {
    const oldestKey = sentMessagesStore.keys().next().value;
    sentMessagesStore.delete(oldestKey);
    botSentMessageIds.delete(oldestKey);
  }
}

function loadJsonFile(filePath, fallback) {
  try {
    if (fs.existsSync(filePath)) {
      return JSON.parse(fs.readFileSync(filePath, 'utf8'));
    }
  } catch {
    // Return fallback on parse or I/O error
  }
  return fallback;
}

function saveJsonFile(filePath, data) {
  try {
    fs.mkdirSync(BASE_AUTH_DIR, { recursive: true });
    fs.writeFileSync(filePath, JSON.stringify(data, null, 2));
  } catch {
    // Ignore write failure
  }
}

function normalizeTenantId(tenantId) {
  return String(tenantId || DEFAULT_TENANT_ID).toLowerCase();
}

function getTenantAuthDir(tenantId) {
  const safeId = String(tenantId || DEFAULT_TENANT_ID).replace(/[^a-zA-Z0-9_-]/g, '');
  if (safeId === DEFAULT_TENANT_ID && fs.existsSync(path.join(BASE_AUTH_DIR, 'creds.json'))) {
    return BASE_AUTH_DIR;
  }
  return path.join(BASE_AUTH_DIR, `tenant_${safeId}`);
}

function purgeCorruptedPeerSessionFiles(authDir, remoteJid) {
  try {
    const userPart = String(remoteJid || '').split('@')[0].split(':')[0];
    if (!userPart) return;
    const files = fs.readdirSync(authDir);
    for (const file of files) {
      if (file.startsWith(`session-${userPart}.`)) {
        fs.rmSync(path.join(authDir, file), { force: true });
        console.log(`[Gateway] Purged stale Signal session file: ${file}`);
      }
    }
  } catch {
    // Ignore file removal errors
  }
}

function saveLidMapping(lid, jidOrPhone) {
  if (!lid || !jidOrPhone) return;
  const cleanLid = String(lid).split(':')[0].replace(/@lid$/, '');
  const digits = String(jidOrPhone).split('@')[0].split(':')[0].replace(/\D/g, '');
  if (!cleanLid || !digits) return;

  const phone = `+${digits}`;
  if (lidToPhone[cleanLid] !== phone) {
    lidToPhone[cleanLid] = phone;
    saveJsonFile(LID_MAP_FILE, lidToPhone);
    console.log(`[Gateway] Mapped LID ${cleanLid} -> ${phone}`);
  }
}

async function resolvePhoneFromMessage(msg) {
  const remoteJid = msg.key?.remoteJid || '';

  if (remoteJid.endsWith('@s.whatsapp.net')) {
    return `+${remoteJid.replace('@s.whatsapp.net', '').split(':')[0]}`;
  }

  const altJid = msg.key?.remoteJidAlt || msg.key?.senderPn || msg.participant || msg.key?.participant;
  if (altJid && altJid.includes('@s.whatsapp.net')) {
    const phone = `+${altJid.replace('@s.whatsapp.net', '').split(':')[0]}`;
    if (remoteJid.endsWith('@lid')) saveLidMapping(remoteJid, phone);
    return phone;
  }

  if (remoteJid.endsWith('@lid')) {
    const cleanLid = remoteJid.split(':')[0].replace(/@lid$/, '');
    if (lidToPhone[cleanLid]) {
      return lidToPhone[cleanLid];
    }
    if (lastOutboundPhone) {
      saveLidMapping(cleanLid, lastOutboundPhone);
      return lastOutboundPhone;
    }
  }

  return null;
}

function tryDecryptPollSelection(sock, msg, resolvedPhone) {
  const content = normalizeMessageContent(msg.message);
  const pollUpdate = content?.pollUpdateMessage || msg.message?.pollUpdateMessage;
  if (!pollUpdate) return null;

  const pollMsgId = pollUpdate.pollCreationMessageKey?.id;
  const pollRecord = pollMsgId ? pollStore[pollMsgId] : null;
  if (!pollRecord) {
    return null;
  }

  const pollEncKey = Buffer.from(pollRecord.messageSecretHex, 'hex');
  const creatorCandidates = [
    sock?.user?.id ? jidNormalizedUser(sock.user.id) : null,
    sock?.user?.lid ? jidNormalizedUser(sock.user.lid) : null
  ].filter(Boolean);

  const phoneDigits = resolvedPhone ? resolvedPhone.replace(/\D/g, '') : null;
  const voterCandidates = [
    msg.key?.remoteJid ? jidNormalizedUser(msg.key.remoteJid) : null,
    msg.key?.remoteJidAlt ? jidNormalizedUser(msg.key.remoteJidAlt) : null,
    phoneDigits ? `${phoneDigits}@s.whatsapp.net` : null
  ].filter(Boolean);

  for (const pollCreatorJid of creatorCandidates) {
    for (const voterJid of voterCandidates) {
      try {
        const voteMsg = decryptPollVote(pollUpdate.vote, {
          pollEncKey,
          pollCreatorJid,
          pollMsgId,
          voterJid
        });
        const selected = voteMsg?.selectedOptions || [];
        if (selected.length === 0) return null;

        const lastHashHex = Buffer.from(selected[selected.length - 1]).toString('hex');
        const matched = pollRecord.optionsMap[lastHashHex];
        if (matched) {
          return matched;
        }
      } catch {
        // Try next candidate pair
      }
    }
  }

  return null;
}

async function forwardInboundToApi(payload) {
  const urlsToTry = [
    API_INBOUND_URL,
    'https://localhost:7227/api/whatsapp/baileys-inbound',
    'https://localhost:7120/Dashboard/BaileysInbound',
    'http://localhost:5281/Dashboard/BaileysInbound'
  ];

  for (const url of urlsToTry) {
    try {
      const res = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload)
      });
      if (res.ok) {
        writeLog('INFO', `[Gateway] Forwarded inbound reply from ${payload.customerPhone} ("${payload.textBody || payload.buttonId}") to ${url} -> HTTP ${res.status}`);
        return;
      }
      writeLog('WARN', `[Gateway] Inbound forward to ${url} returned HTTP ${res.status}`);
    } catch (err) {
      writeLog('WARN', `[Gateway] Inbound forward to ${url} failed: ${err?.message || err}`);
    }
  }
  writeLog('ERROR', '[Gateway] Could not forward inbound message to any active endpoint.');
}

async function getOrCreateSession(tenantId = DEFAULT_TENANT_ID) {
  const key = normalizeTenantId(tenantId);
  if (sessions.has(key)) {
    const existing = sessions.get(key);
    if (existing.connectionState === ConnectionState.DISCONNECTED && !existing.reconnectTimer && !existing.isStarting) {
      await startTenantWhatsApp(existing);
    }
    return existing;
  }

  const session = {
    tenantId: key,
    sock: null,
    connectionState: ConnectionState.INITIALIZING,
    latestQrDataUrl: null,
    connectedPhone: null,
    reconnectTimer: null,
    isStarting: false
  };
  sessions.set(key, session);

  await startTenantWhatsApp(session);
  return session;
}

async function startTenantWhatsApp(session) {
  if (session.isStarting) return;
  session.isStarting = true;

  if (session.reconnectTimer) {
    clearTimeout(session.reconnectTimer);
    session.reconnectTimer = null;
  }

  try {
    if (session.sock) {
      try { session.sock.end(); } catch { }
      session.sock = null;
    }

    session.connectionState = ConnectionState.INITIALIZING;
    const authDir = getTenantAuthDir(session.tenantId);
    fs.mkdirSync(authDir, { recursive: true });

    const { state, saveCreds } = await useMultiFileAuthState(authDir);
    const { version } = await fetchLatestBaileysVersion();

    const sock = makeWASocket({
      version,
      auth: state,
      logger: pino({ level: 'warn' }, pino.destination({ dest: GATEWAY_LOG_FILE, sync: false })),
      printQRInTerminal: false,
      browser: ['ConfirmOrder', 'Chrome', '1.0.0'],
      syncFullHistory: false,
      markOnlineOnConnect: true,
      getMessage: async (key) => {
        if (key?.id && sentMessagesStore.has(key.id)) {
          return sentMessagesStore.get(key.id);
        }
        return { conversation: '' };
      }
    });

    session.sock = sock;

    sock.ev.on('creds.update', saveCreds);

    sock.ev.on('chats.phoneNumberShare', ({ lid, jid }) => {
      saveLidMapping(lid, jid);
    });

    sock.ev.on('contacts.upsert', (contacts) => {
      for (const c of contacts || []) {
        if (c.lid && c.id && c.id.endsWith('@s.whatsapp.net')) {
          saveLidMapping(c.lid, c.id);
        }
      }
    });

    sock.ev.on('contacts.update', (contacts) => {
      for (const c of contacts || []) {
        if (c.lid && c.id && c.id.endsWith('@s.whatsapp.net')) {
          saveLidMapping(c.lid, c.id);
        }
      }
    });

    sock.ev.on('connection.update', (update) => handleConnectionUpdate(session, sock, authDir, update));
    sock.ev.on('messages.upsert', (event) => handleMessagesUpsert(session, sock, authDir, event));
    sock.ev.on('messages.update', (updates) => handleMessagesUpdate(session, sock, updates));
  } finally {
    session.isStarting = false;
  }
}

async function handleConnectionUpdate(session, sock, authDir, update) {
  if (session.sock !== sock) return;
  const { connection, lastDisconnect, qr } = update;

  if (qr) {
    session.connectionState = ConnectionState.WAITING_FOR_QR;
    session.connectedPhone = null;
    session.latestQrDataUrl = await QRCode.toDataURL(qr);
    console.log(`[Gateway][Tenant: ${session.tenantId}] QR Code ready!`);
  }

  if (connection === 'close') {
    const statusCode = lastDisconnect?.error?.output?.statusCode;
    const isLoggedOut = statusCode === DisconnectReason.loggedOut;
    session.connectionState = ConnectionState.DISCONNECTED;
    session.latestQrDataUrl = null;
    session.connectedPhone = null;

    writeLog('INFO', `[Gateway][Tenant: ${session.tenantId}] Connection closed (code ${statusCode}). LoggedOut: ${isLoggedOut}`);

    if (isLoggedOut) {
      try {
        fs.rmSync(authDir, { recursive: true, force: true });
      } catch {
        // Ignore cleanup errors
      }
    }

    if (session.reconnectTimer) clearTimeout(session.reconnectTimer);
    session.reconnectTimer = setTimeout(() => {
      startTenantWhatsApp(session).catch((e) => writeLog('ERROR', `[Gateway] Reconnect error: ${e.message}`));
    }, RECONNECT_DELAY_MS);
  } else if (connection === 'open') {
    session.connectionState = ConnectionState.CONNECTED;
    session.latestQrDataUrl = null;
    session.connectedPhone = sock.user?.id?.split(':')[0] || 'Unknown';
    writeLog('INFO', `[Gateway][Tenant: ${session.tenantId}] WhatsApp connected as +${session.connectedPhone}`);
  }
}

function extractTextFromNormalizedContent(content, rawMessage) {
  if (!content && !rawMessage) return '';
  const target = content || rawMessage;
  return (
    target.conversation ||
    target.extendedTextMessage?.text ||
    target.buttonsResponseMessage?.selectedDisplayText ||
    target.templateButtonReplyMessage?.selectedDisplayText ||
    target.listResponseMessage?.title ||
    rawMessage?.conversation ||
    rawMessage?.extendedTextMessage?.text ||
    ''
  );
}

async function processDecodedMessage(session, sock, msg) {
  const remoteJid = msg.key?.remoteJid || '';
  if (remoteJid.endsWith('@g.us') || remoteJid === 'status@broadcast') return;

  // Ignore messages sent by our own bot API
  if (msg.key?.id && botSentMessageIds.has(msg.key.id)) return;

  const content = normalizeMessageContent(msg.message);
  const textBody = extractTextFromNormalizedContent(content, msg.message);

  // If fromMe is true (e.g. merchant typed in chat on their own phone), only process explicit customer action keywords (1, 2, 3, تأكيد, إلغاء, دعم)
  if (msg.key?.fromMe) {
    const clean = textBody.trim().toLowerCase();
    const isActionKeyword = ['1', '2', '3', 'تأكيد', 'تاكيد', 'إلغاء', 'الغاء', 'دعم', 'طلب الدعم', 'confirm', 'cancel', 'support'].includes(clean);
    if (!isActionKeyword) return;
  }

  const phone = await resolvePhoneFromMessage(msg);
  if (!phone) {
    writeLog('WARN', `[Gateway] Could not resolve phone for inbound message from JID: ${remoteJid} (keys=${JSON.stringify(msg.key)})`);
    return;
  }

  const effectiveTenantId = session.tenantId !== DEFAULT_TENANT_ID ? session.tenantId : null;

  if (content?.pollUpdateMessage || msg.message?.pollUpdateMessage) {
    const selected = tryDecryptPollSelection(sock, msg, phone);
    if (selected) {
      console.log(`[Gateway][Tenant: ${session.tenantId}] Poll tap from ${phone}: ${selected.id}`);
      await forwardInboundToApi({
        tenantId: effectiveTenantId,
        customerPhone: phone,
        buttonId: selected.id,
        textBody: null,
        externalMessageId: msg.key.id
      });
    }
    return;
  }

  if (!textBody.trim()) return;

  writeLog('INFO', `[Gateway][Tenant: ${session.tenantId}] Inbound text from ${phone} (fromMe=${!!msg.key?.fromMe}): "${textBody.trim()}"`);
  await forwardInboundToApi({
    tenantId: effectiveTenantId,
    customerPhone: phone,
    buttonId: null,
    textBody: textBody.trim(),
    externalMessageId: msg.key.id
  });
}

async function handleMessagesUpsert(session, sock, authDir, { messages, type }) {
  for (const msg of messages) {
    const remoteJid = msg.key?.remoteJid || '';
    if (remoteJid.endsWith('@g.us') || remoteJid === 'status@broadcast') continue;

    const preview = extractTextFromNormalizedContent(normalizeMessageContent(msg.message), msg.message);
    writeLog('INFO', `[Gateway] messages.upsert type=${type} from=${remoteJid} alt=${msg.key?.remoteJidAlt || ''} fromMe=${!!msg.key?.fromMe} hasMsg=${!!msg.message} stub=${msg.messageStubType || ''} text="${preview.slice(0, 60)}"`);

    if (!msg.message) {
      writeLog('WARN', `[Gateway] Undecryptable message stub (type=${msg.messageStubType}) from ${remoteJid}. Resetting peer Signal session for retry...`);
      purgeCorruptedPeerSessionFiles(authDir, remoteJid);
      continue;
    }

    try {
      await processDecodedMessage(session, sock, msg);
    } catch (err) {
      writeLog('ERROR', `[Gateway] processDecodedMessage failed: ${err?.stack || err?.message || err}`);
    }
  }
}

async function handleMessagesUpdate(session, sock, updates) {
  for (const { key, update } of updates || []) {
    if (update?.message) {
      await processDecodedMessage(session, sock, { key, message: update.message });
    }
  }
}

function findConnectedSession(tenantId) {
  const key = normalizeTenantId(tenantId);
  return sessions.get(key) || null;
}

app.get('/status', async (req, res) => {
  const tenantId = req.query.tenantId || DEFAULT_TENANT_ID;
  const connected = findConnectedSession(tenantId);
  const session = (connected && connected.connectionState === ConnectionState.CONNECTED)
    ? connected
    : await getOrCreateSession(tenantId);
  res.json({
    tenantId: session.tenantId,
    state: session.connectionState,
    connectedPhone: session.connectedPhone,
    qrDataUrl: session.latestQrDataUrl
  });
});

app.post('/logout', async (req, res) => {
  const tenantId = normalizeTenantId(req.body?.tenantId || req.query?.tenantId);
  const session = sessions.get(tenantId);
  const authDir = getTenantAuthDir(tenantId);

  if (session) {
    if (session.reconnectTimer) clearTimeout(session.reconnectTimer);
    try {
      await session.sock?.logout();
    } catch { }
    try {
      session.sock?.end();
    } catch { }
    sessions.delete(tenantId);
  }

  try {
    fs.rmSync(authDir, { recursive: true, force: true });
  } catch { }

  const freshSession = await getOrCreateSession(tenantId);
  res.json({
    message: 'Logged out and initialized new QR session.',
    state: freshSession.connectionState
  });
});

app.post('/send', async (req, res) => {
  const { tenantId, phone, text } = req.body || {};
  if (!phone || !text) {
    return res.status(400).json({ error: 'phone and text are required.' });
  }

  const session = findConnectedSession(tenantId);
  if (!session || !session.sock || session.connectionState !== ConnectionState.CONNECTED) {
    const currentState = session ? session.connectionState : 'not_initialized';
    return res.status(503).json({ error: `WhatsApp is not connected (state: ${currentState}).` });
  }

  const sock = session.sock;

  try {
    const digits = String(phone).replace(/\D/g, '');
    let targetJid = `${digits}@s.whatsapp.net`;
    lastOutboundPhone = `+${digits}`;

    try {
      const lookup = await sock.onWhatsApp(digits);
      if (Array.isArray(lookup) && lookup.length > 0) {
        const entry = lookup[0];
        if (entry?.jid) targetJid = entry.jid;
        if (entry?.lid) saveLidMapping(entry.lid, targetJid);
      }
    } catch { }

    const result = await sock.sendMessage(targetJid, { text });
    cacheSentMessage(result);

    const messageId = result?.key?.id || `baileys_${Date.now()}`;
    console.log(`[Gateway][Tenant: ${session.tenantId}] Sent single confirmation message to ${phone} (JID: ${targetJid}, id: ${messageId})`);

    res.json({ messageId });
  } catch (err) {
    console.error('[Gateway] Send failed:', err);
    res.status(500).json({ error: err.message });
  }
});

app.get('/', async (req, res) => {
  const tenantId = req.query.tenantId || DEFAULT_TENANT_ID;
  const connected = findConnectedSession(tenantId);
  const session = (connected && connected.connectionState === ConnectionState.CONNECTED)
    ? connected
    : await getOrCreateSession(tenantId);
  res.setHeader('Content-Type', 'text/html; charset=utf-8');
  res.send(renderQrStatusHtml(session));
});

function renderQrStatusHtml(session) {
  const isConnected = session.connectionState === ConnectionState.CONNECTED;
  const isWaitingForQr = session.connectionState === ConnectionState.WAITING_FOR_QR;
  const badgeClass = isConnected ? 'connected' : isWaitingForQr ? 'waiting' : 'disconnected';
  const badgeText = isConnected
    ? `متصل بنجاح (+${session.connectedPhone})`
    : isWaitingForQr
      ? 'امسح الـ QR Code من واتساب'
      : `الحالة: ${session.connectionState}`;

  return `<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
  <meta charset="utf-8" />
  <meta http-equiv="refresh" content="4" />
  <title>ConfirmOrder - ربط واتساب (QR)</title>
  <style>
    body { font-family: system-ui, sans-serif; background: #0f172a; color: #f8fafc; display: flex; align-items: center; justify-content: center; min-height: 100vh; margin: 0; }
    .card { background: #1e293b; padding: 32px; border-radius: 16px; text-align: center; max-width: 420px; box-shadow: 0 10px 30px rgba(0,0,0,0.4); }
    .badge { display: inline-block; padding: 6px 14px; border-radius: 999px; font-weight: bold; margin-bottom: 16px; }
    .connected { background: #16a34a; }
    .waiting { background: #d97706; }
    .disconnected { background: #dc2626; }
    img { background: white; padding: 12px; border-radius: 12px; width: 260px; height: 260px; }
  </style>
</head>
<body>
  <div class="card">
    <h2>ربط واتساب - ConfirmOrder</h2>
    <div class="badge ${badgeClass}">${badgeText}</div>
    ${session.latestQrDataUrl ? `<div><img src="${session.latestQrDataUrl}" alt="WhatsApp QR Code" /><p>افتح واتساب على موبايلك &larr; الأجهزة المرتبطة &larr; ربط جهاز</p></div>` : ''}
    ${isConnected ? `<p>الواتساب مربوط وجاهز لاستقبال وإرسال رسائل تأكيد الأوردرات!</p>` : ''}
  </div>
</body>
</html>`;
}

function restoreExistingSessions() {
  try {
    if (!fs.existsSync(BASE_AUTH_DIR)) return;
    if (fs.existsSync(path.join(BASE_AUTH_DIR, 'creds.json'))) {
      getOrCreateSession(DEFAULT_TENANT_ID).catch(() => {});
    }
    const entries = fs.readdirSync(BASE_AUTH_DIR, { withFileTypes: true });
    for (const entry of entries) {
      if (entry.isDirectory() && entry.name.startsWith('tenant_')) {
        const tenantId = entry.name.replace(/^tenant_/, '');
        if (fs.existsSync(path.join(BASE_AUTH_DIR, entry.name, 'creds.json'))) {
          getOrCreateSession(tenantId).catch(() => {});
        }
      }
    }
  } catch { }
}

const server = app.listen(PORT, () => {
  console.log(`[Gateway] ConfirmOrder Multi-Tenant WhatsApp Gateway listening on http://localhost:${PORT}`);
  restoreExistingSessions();
});

server.on('error', (err) => {
  if (err.code === 'EADDRINUSE') {
    console.log(`[Gateway] Port ${PORT} is already in use by another instance. Exiting duplicate process.`);
    process.exit(0);
  }
});
