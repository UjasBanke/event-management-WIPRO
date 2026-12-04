/* XYZ Events - dependency-free single-page app. Talks to the ASP.NET Core API under /api.
   All dynamic text is inserted with textContent (via h()), so user input can never inject HTML. */
'use strict';

const CATEGORIES = ['Conference', 'Training', 'Workshop', 'Webinar', 'Hackathon', 'Cultural'];
const ROLES = ['SuperAdmin', 'Organiser', 'Participant'];
const $app = document.getElementById('app');
const $nav = document.getElementById('nav');
const $foot = document.getElementById('side-foot');

// ---------- session ----------
const store = {
  get(k) { try { return localStorage.getItem(k); } catch { return null; } },
  set(k, v) { try { localStorage.setItem(k, v); } catch { /* storage unavailable */ } },
  del(k) { try { localStorage.removeItem(k); } catch { /* ignore */ } }
};
let session = (() => { try { return JSON.parse(store.get('session') || 'null'); } catch { return null; } })();
if (session && new Date(session.expiresAtUtc) < new Date()) { session = null; store.del('session'); }
const user = () => session && session.user;
const hasRole = (...r) => !!user() && r.includes(user().role);
const isManager = () => hasRole('Organiser', 'SuperAdmin');
let unread = 0;

function setSession(auth) { session = { token: auth.token, expiresAtUtc: auth.expiresAtUtc, user: auth.user }; store.set('session', JSON.stringify(session)); }
function logout() { session = null; unread = 0; store.del('session'); go('/login'); }

// ---------- helpers ----------
function h(tag, attrs, ...kids) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs || {})) {
    if (v === false || v == null) continue;
    if (k.startsWith('on')) el.addEventListener(k.slice(2), v);
    else if (k === 'class') el.className = v;
    else if (k === 'value') el.value = v;
    else el.setAttribute(k, v === true ? '' : v);
  }
  for (const kid of kids.flat()) if (kid != null && kid !== false) el.append(kid.nodeType ? kid : document.createTextNode(kid));
  return el;
}
const utc = s => new Date(/Z$|[+-]\d\d:\d\d$/.test(s) ? s : s + 'Z');
const fmt = s => utc(s).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
const toLocalInput = s => { const d = utc(s), p = n => String(n).padStart(2, '0'); return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`; };
const tag = t => h('span', { class: 'tag ' + t }, t);
function toast(msg, bad) { const t = document.getElementById('toast'); t.textContent = msg; t.className = 'toast show' + (bad ? ' bad' : ''); clearTimeout(toast.t); toast.t = setTimeout(() => t.className = 'toast', 3000); }
const go = path => { location.hash = '#' + path; };

// ---------- visual helpers: theme, emoji, count-up, confetti, ripple ----------
const EMOJI = { Conference: '🎤', Training: '🎓', Workshop: '🛠️', Webinar: '💻', Hackathon: '🚀', Cultural: '🎭' };
const PALETTE = ['#7c5cff', '#00c2ff', '#ff5ca8', '#10b981', '#f59e0b', '#f97316'];
let theme = store.get('theme') || 'dark';
document.documentElement.dataset.theme = theme;
function toggleTheme() { theme = theme === 'dark' ? 'light' : 'dark'; store.set('theme', theme); document.documentElement.dataset.theme = theme; renderNav(); }
function countUp(el, to, { dec = 0, suffix = '' } = {}) {
  const t0 = performance.now(), dur = 900;
  const tick = now => { const p = Math.min(1, (now - t0) / dur), e = 1 - Math.pow(1 - p, 3); el.textContent = (to * e).toFixed(dec) + suffix; if (p < 1 && el.isConnected) requestAnimationFrame(tick); };
  requestAnimationFrame(tick);
}
function confetti() {
  const colors = [...PALETTE, '#ffffff'];
  for (let i = 0; i < 70; i++) {
    const c = h('i', { class: 'confetti', style: `left:${Math.random() * 100}vw;background:${colors[i % colors.length]};animation-delay:${Math.random() * .5}s;animation-duration:${1.3 + Math.random()}s;border-radius:${Math.random() > .5 ? '50%' : '2px'}` });
    document.body.append(c); setTimeout(() => c.remove(), 2800);
  }
}
document.addEventListener('click', e => {
  const b = e.target.closest('button, .btn'); if (!b) return;
  const r = b.getBoundingClientRect(), d = Math.max(r.width, r.height);
  const rip = h('span', { class: 'ripple', style: `width:${d}px;height:${d}px;left:${e.clientX - r.left - d / 2}px;top:${e.clientY - r.top - d / 2}px` });
  b.append(rip); setTimeout(() => rip.remove(), 600);
});
function typer(el, words) {
  let w = 0, i = 0, del = false;
  const step = () => {
    if (!el.isConnected) return;
    const word = words[w];
    el.textContent = word.slice(0, i);
    if (!del && i === word.length) { del = true; return setTimeout(step, 1400); }
    if (del && i === 0) { del = false; w = (w + 1) % words.length; }
    i += del ? -1 : 1; setTimeout(step, del ? 40 : 85);
  };
  step();
}

async function api(path, { method = 'GET', body, blob } = {}) {
  const headers = {};
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (session) headers.Authorization = 'Bearer ' + session.token;
  let res;
  try { res = await fetch('/api' + path, { method, headers, body: body !== undefined ? JSON.stringify(body) : undefined }); }
  catch { throw new Error('Cannot reach the server. Check your connection and try again.'); }
  if (res.status === 401 && session && !path.startsWith('/auth/login')) { session = null; store.del('session'); go('/login'); throw new Error('Your session has expired. Please sign in again.'); }
  if (!res.ok) {
    let msg = 'Request failed (' + res.status + ').';
    try {
      const p = await res.json();
      if (p.errors) msg = Object.values(p.errors).flat().join(' ');
      else msg = p.detail || p.title || msg;
    } catch { /* non-JSON error */ }
    throw new Error(msg);
  }
  if (blob) return res.blob();
  return res.status === 204 ? null : res.json();
}

function errBox(e) { return h('div', { class: 'err', role: 'alert' }, e.message || String(e)); }
async function act(fn, ok) { try { const r = await fn(); if (ok) toast(ok); return r; } catch (e) { toast(e.message, true); } }
function field(label, input) { return h('div', {}, h('label', {}, label), input); }
function mount(...nodes) { $app.replaceChildren(...nodes.flat()); $app.classList.remove('enter'); void $app.offsetWidth; $app.classList.add('enter'); window.scrollTo(0, 0); }

// ---------- navigation ----------
function renderNav() {
  const here = location.hash.replace('#', '') || '/';
  const link = (href, icon, text, extra) => h('a', { href: '#' + href, class: here === href ? 'active' : '' }, h('i', {}, icon), text, extra || null);
  const items = [link('/', '🎟️', 'Discover')];
  if (user()) {
    items.push(link('/my-bookings', '🧾', 'My bookings'));
    if (isManager()) items.push(link('/manage', '🛠️', 'Manage events'), link('/dashboard', '📊', 'Dashboard'));
    if (hasRole('SuperAdmin')) items.push(link('/users', '👥', 'Users'));
    items.push(link('/notifications', '🔔', 'Alerts', unread ? h('span', { class: 'badge-count' }, unread) : null));
    items.push(link('/profile', '⚙️', 'Profile'));
  } else items.push(link('/login', '🔑', 'Sign in'), link('/register', '✨', 'Register'));
  $nav.replaceChildren(...items);
    $foot.replaceChildren(...[
    user() ? h('div', { class: 'usercard' }, h('div', { class: 'avatar' }, user().fullName.trim().charAt(0).toUpperCase()), h('div', {}, h('b', {}, user().fullName.split(' ')[0]), h('small', {}, user().role))) : null,
    h('button', { class: 'ghost sm', onclick: toggleTheme }, theme === 'dark' ? '☀️ Light mode' : '🌙 Dark mode'),
    user() ? h('button', { class: 'ghost sm', onclick: logout }, 'Sign out') : null
  ].filter(Boolean));
}
async function refreshUnread() {
  if (!user()) return;
  try { unread = (await api('/notifications')).filter(n => !n.isRead).length; renderNav(); } catch { /* non-critical */ }
}

// ---------- views: auth ----------
function authForm({ title, fields, submit, onSubmit, footer, intro }) {
  const err = h('div'); const inputs = {};
  const form = h('form', { class: 'card form', onsubmit: async ev => {
    ev.preventDefault(); err.replaceChildren(); btn.disabled = true;
    try { await onSubmit(Object.fromEntries(Object.entries(inputs).map(([k, i]) => [k, i.value]))); }
    catch (e) { err.replaceChildren(errBox(e)); } finally { btn.disabled = false; }
  } });
  const btn = h('button', { type: 'submit' }, submit);
  form.append(h('h1', {}, title), intro ? h('p', { class: 'sub' }, intro) : '');
  for (const f of fields) { inputs[f.name] = h('input', { type: f.type || 'text', required: true, autocomplete: f.auto, minlength: f.min, value: f.value || null }); form.append(field(f.label, inputs[f.name])); }
  form.append(err, h('div', { style: 'margin-top:16px' }, btn), h('p', { class: 'meta' }, footer));
  return form;
}

function viewLogin() {
  mount(authForm({
    title: 'Sign in', submit: 'Sign in', intro: 'Welcome back to XYZ Events.',
    fields: [{ name: 'email', label: 'Email', type: 'email', auto: 'username' }, { name: 'password', label: 'Password', type: 'password', auto: 'current-password' }],
    onSubmit: async v => { setSession(await api('/auth/login', { method: 'POST', body: v })); await refreshUnread(); go('/'); },
    footer: [h('a', { href: '#/forgot' }, 'Forgot password?'), ' · ', h('a', { href: '#/register' }, 'Create an account')]
  }));
}
function viewRegister() {
  mount(authForm({
    title: 'Create account', submit: 'Register', intro: 'New accounts are Participants. A Super Admin can promote you to Organiser.',
    fields: [{ name: 'fullName', label: 'Full name', auto: 'name', min: 2 }, { name: 'email', label: 'Email', type: 'email', auto: 'username' },
             { name: 'password', label: 'Password (8+ chars, upper, lower, digit)', type: 'password', auto: 'new-password', min: 8 }],
    onSubmit: async v => { setSession(await api('/auth/register', { method: 'POST', body: v })); go('/'); },
    footer: [h('a', { href: '#/login' }, 'Already registered? Sign in')]
  }));
}
function viewForgot() {
  mount(authForm({
    title: 'Forgot password', submit: 'Request reset', intro: 'Enter your email to receive a reset token.',
    fields: [{ name: 'email', label: 'Email', type: 'email' }],
    onSubmit: async v => {
      const r = await api('/auth/forgot-password', { method: 'POST', body: v });
      toast(r.message);
      if (r.resetToken) { sessionStorage.setItem('reset', JSON.stringify({ email: v.email, token: r.resetToken })); go('/reset'); }
    },
    footer: [h('a', { href: '#/reset' }, 'I already have a token'), ' · ', h('a', { href: '#/login' }, 'Back to sign in')]
  }));
}
function viewReset() {
  let pre = {}; try { pre = JSON.parse(sessionStorage.getItem('reset') || '{}'); } catch { /* ignore */ }
  mount(authForm({
    title: 'Reset password', submit: 'Reset password',
    intro: pre.token ? 'Development mode: the token was filled in for you (in production it is emailed).' : 'Paste the token from your email.',
    fields: [{ name: 'email', label: 'Email', type: 'email', value: pre.email }, { name: 'token', label: 'Reset token', value: pre.token },
             { name: 'newPassword', label: 'New password', type: 'password', auto: 'new-password', min: 8 }],
    onSubmit: async v => { await api('/auth/reset-password', { method: 'POST', body: v }); sessionStorage.removeItem('reset'); toast('Password reset. Please sign in.'); go('/login'); },
    footer: [h('a', { href: '#/login' }, 'Back to sign in')]
  }));
}

async function viewProfile() {
  const err = h('div');
  const name = h('input', { value: user().fullName, required: true, minlength: 2 });
  const cur = h('input', { type: 'password', required: true, autocomplete: 'current-password' });
  const nw = h('input', { type: 'password', required: true, minlength: 8, autocomplete: 'new-password' });
  mount(h('h1', {}, 'My profile'), h('p', { class: 'sub' }, user().email + ' · ' + user().role),
    h('div', { class: 'row', style: 'align-items:flex-start' },
      h('form', { class: 'card form wide grow', onsubmit: async e => { e.preventDefault();
        await act(async () => { const u = await api('/auth/me', { method: 'PUT', body: { fullName: name.value } }); session.user = u; store.set('session', JSON.stringify(session)); renderNav(); }, 'Profile updated'); } },
        h('h2', {}, 'Details'), field('Full name', name), h('div', { style: 'margin-top:16px' }, h('button', {}, 'Save'))),
      h('form', { class: 'card form wide grow', onsubmit: async e => { e.preventDefault();
        const ok = await act(() => api('/auth/change-password', { method: 'POST', body: { currentPassword: cur.value, newPassword: nw.value } }).then(() => true), 'Password changed');
        if (ok) { cur.value = ''; nw.value = ''; } } },
        h('h2', {}, 'Change password'), field('Current password', cur), field('New password', nw), err, h('div', { style: 'margin-top:16px' }, h('button', {}, 'Change password')))));
}

// ---------- views: browsing & booking ----------
function eventCard(ev) {
  const full = ev.seatsLeft <= 0, hot = !full && (ev.seatsLeft <= 5 || ev.seatsLeft / ev.capacity <= 0.2);
  const pct = Math.min(100, ev.confirmedCount / ev.capacity * 100), d = utc(ev.startsAtUtc);
  const tilt = e => { const el = e.currentTarget, r = el.getBoundingClientRect(); el.style.setProperty('--ry', ((e.clientX - r.left) / r.width - .5) * 9 + 'deg'); el.style.setProperty('--rx', -((e.clientY - r.top) / r.height - .5) * 9 + 'deg'); };
  const untilt = e => { e.currentTarget.style.setProperty('--ry', '0deg'); e.currentTarget.style.setProperty('--rx', '0deg'); };
  return h('article', { class: 'card poster cat-' + ev.category, onmousemove: tilt, onmouseleave: untilt },
    h('div', { class: 'cover' },
      h('div', { class: 'datebadge' }, h('b', {}, d.getDate()), h('small', {}, d.toLocaleString([], { month: 'short' }))),
      ev.status !== 'Published' ? tag(ev.status) : null, h('em', {}, EMOJI[ev.category] || '🎫')),
    h('div', { class: 'pbody' },
      h('div', { class: 'row' }, h('span', { class: 'meta' }, ev.category), full ? h('span', { class: 'pill full' }, 'Sold out') : hot ? h('span', { class: 'pill hot' }, '🔥 Filling fast') : null),
      h('h3', {}, h('a', { href: '#/events/' + ev.id }, ev.title)),
      h('div', { class: 'meta' }, '📍 ' + ev.location + '  ·  🕒 ' + d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })),
      h('div', { class: 'seatrow' },
        h('div', { class: 'ring ' + (full ? 'full' : hot ? 'hot' : ''), style: '--p:' + pct }, h('span', {}, Math.round(pct) + '%')),
        h('div', { class: 'grow meta' }, full ? 'Full' : ev.seatsLeft + ' seats left', h('br'), ev.waitlistCount ? ev.waitlistCount + ' on waitlist' : ev.confirmedCount + '/' + ev.capacity + ' booked'),
        h('a', { class: 'btn sm', href: '#/events/' + ev.id }, ev.isOpenForBooking ? (full ? 'Waitlist' : 'Book') : 'View'))));
}

async function viewEvents() {
  const q = h('input', { placeholder: 'Search events, topics, locations…', 'aria-label': 'Search events' });
  const typed = h('span', { class: 'typed' });
  const sEvents = h('b', {}, '0'), sSeats = h('b', {}, '0'), sCats = h('b', {}, '0');
  const list = h('div', { class: 'grid' }), chips = h('div', { class: 'chips' });
  let cat = '', up = true;
  const chip = (label, on, fn, style) => h('span', { class: 'chip' + (on ? ' on' : ''), role: 'button', tabindex: '0', style, onclick: fn, onkeydown: e => { if (e.key === 'Enter') e.currentTarget.click(); } }, label);
  const drawChips = () => chips.replaceChildren(
    chip('✨ All', cat === '', () => { cat = ''; drawChips(); load(); }),
    ...CATEGORIES.map(c => chip(EMOJI[c] + ' ' + c, cat === c, () => { cat = c; drawChips(); load(); })),
    chip('⏳ Upcoming only', up, () => { up = !up; drawChips(); load(); }, 'margin-left:auto'));
  const load = async () => {
    list.replaceChildren(...[1, 2, 3, 4, 5, 6].map(() => h('div', { class: 'skeleton' })));
    try {
      const qs = new URLSearchParams({ upcoming: up, pageSize: 60 });
      if (q.value) qs.set('search', q.value); if (cat) qs.set('category', cat);
      const r = await api('/events?' + qs);
      const items = r.items.slice().sort((a, b) => utc(a.startsAtUtc) - utc(b.startsAtUtc));
      list.replaceChildren(...(items.length ? items.map(eventCard) : [h('div', { class: 'empty card', style: 'grid-column:1/-1' }, h('div', { style: 'font-size:48px' }, '🔍'), 'No events match your filters.')]));
      countUp(sEvents, items.length); countUp(sSeats, items.reduce((n, e) => n + Math.max(0, e.seatsLeft), 0)); countUp(sCats, new Set(items.map(e => e.category)).size);
    } catch (e) { list.replaceChildren(errBox(e)); }
  };
  q.addEventListener('input', debounce(load, 300));
  mount(
    h('section', { class: 'hero' },
      h('h1', {}, 'Find events you’ll ', typed),
      h('p', {}, 'Conferences, trainings, workshops, webinars, hackathons and cultural evenings – book a seat in seconds.'),
      h('div', { class: 'searchbox' }, h('span', {}, '🔍'), q),
      h('div', { class: 'hero-stats' }, h('div', {}, sEvents, h('span', {}, 'live events')), h('div', {}, sSeats, h('span', {}, 'seats open')), h('div', {}, sCats, h('span', {}, 'categories')))),
    chips, list);
  drawChips(); typer(typed, ['learn from', 'build at', 'never forget', 'love']); load();
}
function debounce(fn, ms) { let t; return () => { clearTimeout(t); t = setTimeout(fn, ms); }; }

async function viewEvent(id) {
  mount(h('div', { class: 'empty' }, 'Loading…'));
  try {
    const [ev, mine] = await Promise.all([api('/events/' + id), user() ? api('/bookings/mine') : []]);
    const booking = mine.find(b => b.eventId === id && b.status !== 'Cancelled');
    const canManage = isManager() && (hasRole('SuperAdmin') || ev.organiserId === user().id);
    const reload = () => viewEvent(id);
    const actions = [];
    if (!user()) actions.push(h('a', { class: 'btn', href: '#/login' }, 'Sign in to book'));
    else if (booking) {
      actions.push(tag(booking.status), booking.waitlistPosition ? h('span', { class: 'meta' }, 'Waitlist position #' + booking.waitlistPosition) : '',
        h('button', { class: 'danger', onclick: async () => { if (confirm('Cancel your booking?')) { await act(() => api('/bookings/' + booking.id, { method: 'DELETE' }), 'Booking cancelled'); reload(); refreshUnread(); } } }, 'Cancel booking'));
    } else if (ev.isOpenForBooking) {
      actions.push(h('button', { onclick: async () => { const b = await act(() => api('/events/' + id + '/book', { method: 'POST' })); if (b) { toast(b.status === 'Confirmed' ? '🎉 Seat confirmed!' : 'Event is full - you are on the waitlist.'); if (b.status === 'Confirmed') confetti(); reload(); refreshUnread(); } } },
        ev.seatsLeft > 0 ? 'Book my seat' : 'Join waitlist'));
    } else actions.push(h('span', { class: 'meta' }, 'Booking is not open for this event.'));
    mount(h('a', { href: '#/' }, '← All events'),
      h('div', { class: 'detail-cover cover cat-' + ev.category, style: 'margin-top:12px' }, h('em', { style: 'font-size:84px' }, EMOJI[ev.category] || '🎫')),
      h('div', { class: 'card', style: 'position:relative;margin:0 20px' },
        h('div', { class: 'row' }, h('span', { class: 'tag' }, ev.category), tag(ev.status)),
        h('h1', { style: 'margin-top:10px' }, ev.title),
        h('p', { class: 'meta' }, fmt(ev.startsAtUtc) + ' → ' + fmt(ev.endsAtUtc) + ' · ' + ev.location),
        h('p', { style: 'white-space:pre-wrap' }, ev.description || 'No description provided.'),
        h('div', { class: 'bar' }, h('i', { style: 'width:' + Math.min(100, ev.confirmedCount / ev.capacity * 100) + '%' })),
        h('p', { class: 'meta' }, `${ev.confirmedCount} confirmed of ${ev.capacity} · ${Math.max(0, ev.seatsLeft)} seats left · ${ev.waitlistCount} on waitlist`),
        h('div', { class: 'row', style: 'margin-top:12px' }, actions,
          canManage ? [h('a', { class: 'btn ghost', href: '#/manage/' + id + '/participants' }, 'Participants'), h('a', { class: 'btn ghost', href: '#/manage/' + id + '/edit' }, 'Edit')] : '')));
  } catch (e) { mount(errBox(e)); }
}

async function viewMyBookings() {
  mount(h('div', { class: 'empty' }, 'Loading…'));
  try {
    const rows = await api('/bookings/mine');
    mount(h('h1', {}, 'My bookings'), h('p', { class: 'sub' }, 'Your registration history, including waitlisted and cancelled bookings.'),
      rows.length ? h('div', { class: 'table-wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['Event', 'Starts', 'Booking', 'Booked on', ''].map(t => h('th', {}, t)))),
        h('tbody', {}, rows.map(b => h('tr', {},
          h('td', {}, h('a', { href: '#/events/' + b.eventId }, b.eventTitle), h('div', { class: 'meta' }, b.eventLocation)),
          h('td', {}, fmt(b.eventStartsAtUtc)),
          h('td', {}, tag(b.status), b.waitlistPosition ? ' #' + b.waitlistPosition : '', b.attended ? ' ✓ attended' : ''),
          h('td', {}, fmt(b.bookedAtUtc)),
          h('td', {}, b.status !== 'Cancelled' ? h('button', { class: 'danger sm', onclick: async () => { if (confirm('Cancel this booking?')) { await act(() => api('/bookings/' + b.id, { method: 'DELETE' }), 'Booking cancelled'); viewMyBookings(); refreshUnread(); } } }, 'Cancel') : ''))))))
        : h('div', { class: 'card empty' }, 'No bookings yet. ', h('a', { href: '#/' }, 'Browse events')));
  } catch (e) { mount(errBox(e)); }
}

async function viewNotifications() {
  try {
    const rows = await api('/notifications');
    mount(h('h1', {}, 'Notifications'), h('p', { class: 'sub' }, 'Booking confirmations, waitlist promotions, cancellations and reminders.'),
      rows.length ? h('div', { style: 'display:grid;gap:10px' }, rows.map(n => h('div', { class: 'card' + (n.isRead ? '' : ' unread') },
        h('div', { class: 'row between' }, h('b', {}, n.title), h('span', { class: 'meta' }, fmt(n.createdAtUtc))), h('p', { style: 'margin:6px 0' }, n.message),
        n.isRead ? '' : h('button', { class: 'ghost sm', onclick: async () => { await act(() => api('/notifications/' + n.id + '/read', { method: 'POST' })); await refreshUnread(); viewNotifications(); } }, 'Mark as read'))))
        : h('div', { class: 'card empty' }, 'Nothing here yet.'));
    refreshUnread();
  } catch (e) { mount(errBox(e)); }
}

// ---------- views: organiser ----------
async function viewManage() {
  mount(h('div', { class: 'empty' }, 'Loading…'));
  try {
    const r = await api('/events?manage=true&pageSize=100');
    const reload = viewManage;
    mount(h('div', { class: 'row between' }, h('div', {}, h('h1', {}, 'Manage events'), h('p', { class: 'sub' }, hasRole('SuperAdmin') ? 'All events in the system.' : 'Events you organise.')),
        h('a', { class: 'btn', href: '#/manage/new' }, '+ New event')),
      r.items.length ? h('div', { class: 'table-wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['Event', 'Starts', 'Status', 'Seats', 'Actions'].map(t => h('th', {}, t)))),
        h('tbody', {}, r.items.map(ev => h('tr', {},
          h('td', {}, h('a', { href: '#/events/' + ev.id }, ev.title), h('div', { class: 'meta' }, ev.category + ' · ' + ev.location)),
          h('td', {}, fmt(ev.startsAtUtc)), h('td', {}, tag(ev.status)),
          h('td', {}, `${ev.confirmedCount}/${ev.capacity}`, ev.waitlistCount ? h('div', { class: 'meta' }, ev.waitlistCount + ' waitlisted') : ''),
          h('td', {}, h('div', { class: 'row' },
            h('a', { class: 'btn ghost sm', href: '#/manage/' + ev.id + '/edit' }, 'Edit'),
            h('a', { class: 'btn ghost sm', href: '#/manage/' + ev.id + '/participants' }, 'Participants'),
            ev.status === 'Draft' ? h('button', { class: 'sm', onclick: async () => { await act(() => api(`/events/${ev.id}/publish`, { method: 'POST' }), 'Event published'); reload(); } }, 'Publish') : '',
            ev.status === 'Published' ? h('button', { class: 'danger sm', onclick: async () => { if (confirm('Cancel this event? All participants will be notified.')) { await act(() => api(`/events/${ev.id}/cancel`, { method: 'POST' }), 'Event cancelled'); reload(); } } }, 'Cancel') : '',
            ev.status === 'Draft' ? h('button', { class: 'danger sm', onclick: async () => { if (confirm('Delete this draft?')) { await act(() => api('/events/' + ev.id, { method: 'DELETE' }), 'Deleted'); reload(); } } }, 'Delete') : '')))))))
        : h('div', { class: 'card empty' }, 'No events yet. Create your first one!'));
  } catch (e) { mount(errBox(e)); }
}

async function viewEventForm(id) {
  let ev = null;
  try { if (id) ev = await api('/events/' + id); } catch (e) { return mount(errBox(e)); }
  const err = h('div');
  const f = {
    title: h('input', { required: true, minlength: 3, maxlength: 150, value: ev?.title }),
    description: h('textarea', { rows: 5, maxlength: 4000 }, ev?.description || ''),
    category: h('select', {}, CATEGORIES.map(c => h('option', { value: c, selected: ev?.category === c }, c))),
    location: h('input', { required: true, maxlength: 200, value: ev?.location }),
    start: h('input', { type: 'datetime-local', required: true, value: ev ? toLocalInput(ev.startsAtUtc) : null }),
    end: h('input', { type: 'datetime-local', required: true, value: ev ? toLocalInput(ev.endsAtUtc) : null }),
    capacity: h('input', { type: 'number', required: true, min: 1, max: 100000, value: ev?.capacity ?? 50 })
  };
  mount(h('a', { href: '#/manage' }, '← Back'), h('h1', { style: 'margin-top:8px' }, id ? 'Edit event' : 'New event'),
    h('form', { class: 'card form wide', onsubmit: async e => {
      e.preventDefault(); err.replaceChildren();
      const body = { title: f.title.value, description: f.description.value, category: f.category.value, location: f.location.value,
        startsAtUtc: new Date(f.start.value).toISOString(), endsAtUtc: new Date(f.end.value).toISOString(), capacity: +f.capacity.value };
      try {
        const saved = await api(id ? '/events/' + id : '/events', { method: id ? 'PUT' : 'POST', body });
        toast(id ? 'Event updated' : 'Draft created - publish it when ready'); go('/manage'); return saved;
      } catch (x) { err.replaceChildren(errBox(x)); }
    } },
      field('Title', f.title), field('Description', f.description), field('Category', f.category), field('Location', f.location),
      h('div', { class: 'row' }, h('div', { class: 'grow' }, field('Starts', f.start)), h('div', { class: 'grow' }, field('Ends', f.end))),
      field('Capacity (seats)', f.capacity), id ? h('p', { class: 'note' }, 'Raising capacity automatically promotes people from the waitlist.') : '',
      err, h('div', { class: 'row', style: 'margin-top:16px' }, h('button', {}, id ? 'Save changes' : 'Create draft'), h('a', { class: 'btn ghost', href: '#/manage' }, 'Cancel'))));
}

async function viewParticipants(id) {
  mount(h('div', { class: 'empty' }, 'Loading…'));
  try {
    const [ev, rows] = await Promise.all([api('/events/' + id), api(`/events/${id}/participants`)]);
    const reload = () => viewParticipants(id);
    const csv = async () => { const b = await act(() => api(`/reports/events/${id}/attendance.csv`, { blob: true })); if (b) { const a = h('a', { href: URL.createObjectURL(b), download: 'attendance.csv' }); a.click(); } };
    mount(h('a', { href: '#/manage' }, '← Back'),
      h('div', { class: 'row between', style: 'margin-top:8px' }, h('div', {}, h('h1', {}, ev.title), h('p', { class: 'sub' }, `${ev.confirmedCount}/${ev.capacity} confirmed · ${ev.waitlistCount} waitlisted`)),
        h('button', { class: 'ghost', onclick: csv }, 'Download attendance CSV')),
      rows.length ? h('div', { class: 'table-wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['Name', 'Email', 'Status', 'Booked', 'Attended'].map(t => h('th', {}, t)))),
        h('tbody', {}, rows.map(p => h('tr', {}, h('td', {}, p.fullName), h('td', {}, p.email), h('td', {}, tag(p.status)), h('td', {}, fmt(p.bookedAtUtc)),
          h('td', {}, p.status === 'Confirmed' ? h('input', { type: 'checkbox', checked: p.attended, 'aria-label': 'Attended', onchange: async e => { const ok = await act(() => api(`/bookings/${p.bookingId}/attendance`, { method: 'POST', body: { attended: e.target.checked } }).then(() => true), 'Attendance saved'); if (!ok) reload(); } }) : '—'))))))
        : h('div', { class: 'card empty' }, 'No registrations yet.'));
  } catch (e) { mount(errBox(e)); }
}

async function viewDashboard() {
  mount(h('div', { class: 'skeleton' }));
  try {
    const d = await api('/reports/dashboard');
    const stat = (icon, n, label, o) => { const b = h('b', {}, '0'); countUp(b, n, o); return h('div', { class: 'card stat' }, h('div', { class: 'ico' }, icon), b, h('span', {}, label)); };
    const total = d.byCategory.reduce((n, c) => n + c.confirmed, 0);
    let acc = 0;
    const stops = d.byCategory.map((c, i) => { const from = acc / total * 100; acc += c.confirmed; return `${PALETTE[i % PALETTE.length]} ${from}% ${acc / total * 100}%`; });
    const donut = h('div', { class: 'donut', style: 'background:' + (total ? `conic-gradient(${stops.join(',')})` : 'var(--line)') });
    const statusBar = (label, n, color) => h('div', { style: 'margin:10px 0' }, h('div', { class: 'row between' }, h('span', {}, label), h('b', {}, n)),
      h('div', { class: 'bar' }, h('i', { style: `width:${d.totalBookings ? n / d.totalBookings * 100 : 0}%;background:${color}` })));
    mount(h('h1', {}, 'Dashboard'), h('p', { class: 'sub' }, hasRole('SuperAdmin') ? 'System-wide overview.' : 'Overview of your events.'),
      h('div', { class: 'stats' },
        stat('🗓️', d.totalEvents, 'Total events'), stat('✅', d.publishedEvents, 'Published'), stat('📝', d.draftEvents, 'Drafts'), stat('⏳', d.upcomingEvents, 'Upcoming'),
        stat('🎟️', d.confirmedBookings, 'Confirmed bookings'), stat('🕓', d.waitlistedBookings, 'On waitlist'), stat('🚫', d.cancelledBookings, 'Cancelled bookings'),
        stat('📈', d.averageFillPercent, 'Average seat fill', { dec: 0, suffix: '%' })),
      d.usersByRole ? h('div', { class: 'card', style: 'margin-bottom:22px' }, h('h2', {}, '👥 Users by role'), h('div', { class: 'row' }, Object.entries(d.usersByRole).map(([r, n]) => h('span', { class: 'tag' }, r + ': ' + n)))) : null,
      h('div', { class: 'grid', style: 'grid-template-columns:repeat(auto-fit,minmax(340px,1fr))' },
        h('div', { class: 'card' }, h('h2', {}, 'Confirmed seats by category'),
          total ? h('div', { class: 'donutwrap' }, donut, h('div', { class: 'legend' }, d.byCategory.map((c, i) => h('div', {}, h('i', { style: 'background:' + PALETTE[i % PALETTE.length] }), `${EMOJI[c.category] || ''} ${c.category} – ${c.confirmed} seats (${c.events} events)`)))) : h('div', { class: 'meta' }, 'No bookings yet.')),
        h('div', { class: 'card' }, h('h2', {}, 'Booking status'), statusBar('Confirmed', d.confirmedBookings, 'var(--ok)'), statusBar('Waitlisted', d.waitlistedBookings, 'var(--warn)'), statusBar('Cancelled', d.cancelledBookings, 'var(--bad)')),
        h('div', { class: 'card' }, h('h2', {}, '🔥 Top events by fill rate'),
          d.topEvents.length ? d.topEvents.map(e => h('div', { style: 'margin:12px 0' }, h('div', { class: 'row between' }, h('a', { href: '#/events/' + e.eventId }, e.title), h('span', { class: 'meta' }, `${e.confirmed}/${e.capacity} · ${e.fillPercent.toFixed(0)}%`)),
            h('div', { class: 'bar' }, h('i', { style: 'width:' + Math.min(100, e.fillPercent) + '%' })))) : h('div', { class: 'meta' }, 'No data yet.'))));
  } catch (e) { mount(errBox(e)); }
}

// ---------- views: admin ----------
async function viewUsers() {
  mount(h('div', { class: 'empty' }, 'Loading…'));
  try {
    const rows = await api('/users');
    const reload = viewUsers;
    const err = h('div');
    const nf = { fullName: h('input', { required: true, minlength: 2, placeholder: 'Full name' }), email: h('input', { type: 'email', required: true, placeholder: 'Email' }),
      password: h('input', { type: 'password', required: true, minlength: 8, placeholder: 'Temp password' }), role: h('select', {}, ROLES.map(r => h('option', { value: r, selected: r === 'Organiser' }, r))) };
    mount(h('h1', {}, 'Users & roles'), h('p', { class: 'sub' }, 'Create organiser/admin accounts and manage roles.'),
      h('form', { class: 'card', style: 'margin-bottom:20px', onsubmit: async e => { e.preventDefault(); err.replaceChildren();
        try { await api('/users', { method: 'POST', body: Object.fromEntries(Object.entries(nf).map(([k, i]) => [k, i.value])) }); toast('User created'); reload(); } catch (x) { err.replaceChildren(errBox(x)); } } },
        h('h2', {}, 'Create user'), h('div', { class: 'row' }, Object.values(nf).map(i => h('div', { class: 'grow' }, i)), h('button', {}, 'Create')), err),
      h('div', { class: 'table-wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['Name', 'Email', 'Role', 'Status', 'Joined'].map(t => h('th', {}, t)))),
        h('tbody', {}, rows.map(u => h('tr', {}, h('td', {}, u.fullName), h('td', {}, u.email),
          h('td', {}, h('select', { 'aria-label': 'Role', disabled: u.id === user().id, onchange: async e => { await act(() => api(`/users/${u.id}/role`, { method: 'PUT', body: { role: e.target.value } }), 'Role updated'); reload(); } },
            ROLES.map(r => h('option', { value: r, selected: r === u.role }, r)))),
          h('td', {}, u.id === user().id ? tag('You') : h('button', { class: (u.isActive ? 'danger' : 'ghost') + ' sm', onclick: async () => { await act(() => api(`/users/${u.id}/active`, { method: 'PUT', body: { isActive: !u.isActive } }), u.isActive ? 'User deactivated' : 'User activated'); reload(); } }, u.isActive ? 'Deactivate' : 'Activate')),
          h('td', {}, fmt(u.createdAtUtc))))))));
  } catch (e) { mount(errBox(e)); }
}

// ---------- router ----------
const routes = [
  [/^\/$/, viewEvents], [/^\/login$/, viewLogin], [/^\/register$/, viewRegister], [/^\/forgot$/, viewForgot], [/^\/reset$/, viewReset],
  [/^\/events\/([\w-]+)$/, viewEvent],
  [/^\/my-bookings$/, viewMyBookings, 'auth'], [/^\/notifications$/, viewNotifications, 'auth'], [/^\/profile$/, viewProfile, 'auth'],
  [/^\/manage$/, viewManage, 'manager'], [/^\/manage\/new$/, () => viewEventForm(null), 'manager'],
  [/^\/manage\/([\w-]+)\/edit$/, viewEventForm, 'manager'], [/^\/manage\/([\w-]+)\/participants$/, viewParticipants, 'manager'],
  [/^\/dashboard$/, viewDashboard, 'manager'], [/^\/users$/, viewUsers, 'admin']
];
function route() {
  const path = (location.hash.replace(/^#/, '') || '/').split('?')[0];
  renderNav();
  for (const [re, view, need] of routes) {
    const m = path.match(re); if (!m) continue;
    if (need && !user()) return go('/login');
    if ((need === 'manager' && !isManager()) || (need === 'admin' && !hasRole('SuperAdmin'))) return mount(h('div', { class: 'card empty' }, 'You do not have access to this page.'));
    return view(...m.slice(1));
  }
  mount(h('div', { class: 'card empty' }, 'Page not found. ', h('a', { href: '#/' }, 'Go home')));
}
window.addEventListener('hashchange', route);
route();
refreshUnread();
