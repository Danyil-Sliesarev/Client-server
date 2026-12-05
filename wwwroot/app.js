const $ = id => document.getElementById(id);
const types = { room: 'Кімната', desk: 'Робоче місце', equipment: 'Обладнання' };
const roles = { client: 'Клієнт', manager: 'Менеджер', admin: 'Адміністратор' };
const statuses = { pending: 'На розгляді', confirmed: 'Підтверджено', cancelled: 'Скасовано' };
const timeFormat = new Intl.DateTimeFormat('uk-UA', { dateStyle: 'medium', timeStyle: 'short' });
const state = {
    session: null, refresh: null, view: 'catalog', page: 1, bookPage: 1, userPage: 1,
    selected: null, editing: null, editingBooking: null, events: null, register: false
};

class ApiError extends Error {
    constructor(status, message) {
        super(message);
        this.status = status;
    }
}

async function api(url, options = {}, retry = true) {
    const { method = 'GET', body, csrf, anonymous = false } = options;
    const headers = {};
    if (!anonymous && state.session) headers.Authorization = 'Bearer ' + state.session.accessToken;
    if (csrf) headers['X-CSRF-Token'] = csrf;
    if (body && !(body instanceof FormData)) headers['Content-Type'] = 'application/json';
    const response = await fetch(url, {
        method, headers, body: body && !(body instanceof FormData) ? JSON.stringify(body) : body
    });
    const data = (response.headers.get('content-type') || '').includes('json') ? await response.json() : null;
    if (response.status === 401 && retry && !anonymous && state.session) {
        await refreshSession();
        return api(url, options, false);
    }
    if (!response.ok) {
        const validation = data?.errors && Object.values(data.errors).flat().join(' ');
        throw new ApiError(response.status, data?.detail || validation || data?.title || 'Не вдалося виконати запит.');
    }
    return data;
}

async function refreshSession() {
    if (!state.refresh) {
        state.refresh = api('/api/auth/refresh', {
            method: 'POST', anonymous: true, body: { refreshToken: state.session.refreshToken }
        }).then(session => { state.session = session; }).catch(error => {
            applySession(null);
            throw error;
        }).finally(() => { state.refresh = null; });
    }
    return state.refresh;
}

function el(tag, text, className) {
    const element = document.createElement(tag);
    if (text !== undefined) element.textContent = text;
    if (className) element.className = className;
    return element;
}

function action(text, handler, variant = 'secondary') {
    const button = el('button', text, 'button button-' + variant);
    button.type = 'button';
    button.addEventListener('click', () => handle(handler));
    return button;
}

function showError(error, element = $('global-status')) {
    element.textContent = error instanceof ApiError ? error.message : 'Запит не завершився. Спробуйте ще раз.';
}

async function handle(handler, field) {
    try { await handler(); } catch (error) { showError(error, field); }
}

const formData = id => Object.fromEntries(new FormData($(id)));
const money = (amount, currency = 'EUR') => new Intl.NumberFormat('uk-UA', {
    style: 'currency', currency
}).format(amount);
const management = () => ['admin', 'manager'].includes(state.session?.user.role);
const owns = resource => state.session?.user.role === 'admin'
    || state.session?.user.role === 'manager' && state.session.user.id === resource.ownerId;
const localValue = date => new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);

function applySession(session) {
    state.session = session;
    const user = session?.user;
    $('account-name').textContent = user ? user.name + ' · ' + roles[user.role] : '';
    $('account-action').textContent = user ? 'Вийти' : 'Увійти';
    $('new-resource').hidden = !management();
    document.querySelector('[data-view="bookings"]').hidden = !user;
    document.querySelector('[data-view="notices"]').hidden = !user;
    document.querySelector('[data-view="users"]').hidden = user?.role !== 'admin';
    if (!user && state.view !== 'catalog') handle(() => showView('catalog'));
}

function setAuthMode(register) {
    state.register = register;
    $('auth-title').textContent = register ? 'Створення акаунта' : 'Вхід';
    $('registration-name').hidden = !register;
    $('auth-form').elements.name.required = register;
    $('auth-form').elements.password.minLength = register ? 12 : 1;
    $('auth-form').elements.password.autocomplete = register ? 'new-password' : 'current-password';
    $('auth-submit').textContent = register ? 'Зареєструватися' : 'Увійти';
    $('toggle-auth').textContent = register ? 'Вже є акаунт' : 'Створити акаунт';
    $('auth-status').textContent = '';
}

function openAuth() {
    setAuthMode(false);
    $('auth-dialog').showModal();
}

async function showView(name) {
    state.view = name;
    $('global-status').textContent = '';
    for (const section of ['catalog', 'bookings', 'notices', 'users']) $(section).hidden = section !== name;
    for (const nav of document.querySelectorAll('[data-view]')) {
        if (nav.dataset.view === name) nav.setAttribute('aria-current', 'page');
        else nav.removeAttribute('aria-current');
    }
    if (name === 'catalog') await loadCatalog();
    if (name === 'bookings') await loadBookings();
    if (name === 'notices') await loadNotices();
    if (name === 'users') await loadUsers();
}

function showPage(data, wrapper, display, prev, next) {
    const pages = Math.ceil(data.total / data.pageSize);
    $(wrapper).hidden = pages <= 1;
    $(display).textContent = data.pageNumber + ' / ' + Math.max(1, pages);
    $(prev).disabled = data.pageNumber <= 1;
    $(next).disabled = data.pageNumber >= pages;
}

let catalogRequest = 0;
async function loadCatalog() {
    const request = ++catalogRequest;
    const query = new URLSearchParams({ page: state.page, pageSize: 9 });
    for (const [k,v] of Object.entries(formData('filters'))) if (v.trim()) query.set(k,v.trim());
    const data = await api('/api/resources?' + query);
    if (request !== catalogRequest) return;
    if (data.items.length === 0 && state.page > 1) {
        state.page = Math.max(1, Math.ceil(data.total / data.pageSize));
        return loadCatalog();
    }
    $('catalog-count').textContent = 'Знайдено: ' + data.total;
    const cards = data.items.map(resource => {
        const card = el('article', undefined, 'card');
        const cover = el('div', undefined, 'card-cover ' + resource.type);
        if (resource.photoUrl) {
            const image = el('img');
            image.src = resource.photoUrl + '?v=' + request;
            image.alt = '';
            image.loading = 'lazy';
            image.addEventListener('error', () => image.remove(), { once: true });
            cover.append(image);
        }
        const body = el('div', undefined, 'card-body');
        const buttons = el('div', undefined, 'card-actions');
        buttons.append(action('Доступність', () => openResource(resource), 'primary'));
        if (owns(resource)) {
            buttons.append(action('Редагувати', () => openEditor(resource)));
            buttons.append(action('Видалити', async () => {
                if (!confirm('Видалити цей ресурс?')) return;
                await api('/api/resources/' + resource.id, { method: 'DELETE' });
                await loadCatalog();
            }));
        }
        body.append(el('span', types[resource.type], 'tag'), el('h3', resource.name),
            el('p', resource.description), el('p', money(resource.hourlyPriceCents / 100) + ' / год', 'price'), buttons);
        card.append(cover, body);
        return card;
    });
    $('resource-list').replaceChildren(...(cards.length ? cards : [el('p', 'Ресурси за цими умовами не знайдено.', 'empty')]));
    showPage(data, 'pagination', 'catalog-page', 'prev', 'next');
}

function openEditor(resource) {
    state.editing = resource;
    const form = $('edit-form');
    form.reset();
    $('edit-title').textContent = resource ? 'Редагувати ресурс' : 'Новий ресурс';
    $('edit-status').textContent = '';
    if (resource) {
        form.elements.name.value = resource.name;
        form.elements.type.value = resource.type;
        form.elements.price.value = (resource.hourlyPriceCents / 100).toFixed(2);
        form.elements.description.value = resource.description;
    }
    $('edit-dialog').showModal();
}

function resourceRoute(resource = state.selected) {
    return '/api/resources/' + resource.id;
}

async function openResource(resource, booking = null) {
    const date = booking ? new Date(booking.startsAt) : new Date(Date.now() + 86400000);
    date.setSeconds(0, 0);
    const form = $('book-form');
    state.selected = resource;
    state.editingBooking = booking;
    $('resource-title').textContent = resource.name;
    $('resource-description').textContent = resource.description;
    $('resource-price').textContent = money(resource.hourlyPriceCents / 100) + ' / год';
    $('resource-status').textContent = '';
    $('review-status').textContent = '';
    $('currency').value = 'EUR';
    $('availability-form').elements.day.value = date.toISOString().slice(0, 10);
    $('slot-list').textContent = 'Завантаження доступності…';
    $('reviews').replaceChildren();
    $('review-form').reset();
    form.reset();
    form.elements.startsAt.value = localValue(date);
    form.elements.endsAt.value = localValue(booking ? new Date(booking.endsAt) : new Date(date.getTime() + 3600000));
    form.elements.note.value = booking?.note || '';
    const canBook = state.session?.user.role === 'client' || Boolean(booking && state.session?.user.role === 'admin');
    form.hidden = !canBook;
    $('details-login').hidden = Boolean(state.session);
    $('review-form').hidden = state.session?.user.role !== 'client';
    $('booking-submit').textContent = booking ? 'Зберегти зміни' : 'Забронювати';
    $('resource-dialog').showModal();
    state.events?.close();
    state.events = new EventSource(resourceRoute() + '/events');
    state.events.addEventListener('availability', () => handle(loadAvailability, $('resource-status')));
    await Promise.all([loadAvailability(), loadReviews()]);
}

let availabilityRequest = 0;
async function loadAvailability() {
    const resource = state.selected;
    if (!resource) return;
    const day = $('availability-form').elements.day.value;
    if (!day) return;
    const request = ++availabilityRequest;
    const data = await api(resourceRoute(resource) + '/availability?day=' + encodeURIComponent(day));
    if (state.selected !== resource || request !== availabilityRequest) return;
    const hhmm = value => value.slice(11, 16);
    $('slot-list').textContent = data.occupied.length
        ? 'Зайнято (UTC): ' + data.occupied.map(s => hhmm(s.startsAt) + '–' + (s.endsAt.slice(0,10) > day ? '24:00' : hhmm(s.endsAt))).join(', ')
        : 'Зайнятих проміжків на цю дату немає.';
}

async function loadReviews() {
    const resource = state.selected;
    const rows = await api(resourceRoute(resource) + '/reviews');
    if (state.selected !== resource) return;
    $('reviews').replaceChildren(...(rows.length ? rows.map(review =>
        el('p', review.author + ' · ' + review.rating + '/5 · ' + review.text)
    ) : [el('p', 'Відгуків ще немає.')]));
}

async function loadBookings() {
    const query = new URLSearchParams({ page: state.bookPage, pageSize: 12 });
    if ($('booking-status').value) query.set('status', $('booking-status').value);
    const data = await api('/api/bookings?' + query);
    if (data.items.length === 0 && state.bookPage > 1) {
        state.bookPage = Math.max(1, Math.ceil(data.total / data.pageSize));
        return loadBookings();
    }
    const records = data.items.map(booking => {
        const record = el('article', undefined, 'record');
        const text = el('div');
        text.append(el('h3', booking.resource.name), el('span', statuses[booking.status], 'tag'),
            el('p', timeFormat.format(new Date(booking.startsAt)) + ' — ' + timeFormat.format(new Date(booking.endsAt))));
        if (booking.note) text.append(el('p', booking.note));
        const actions = el('div', undefined, 'row-actions');
        const path = '/api/bookings/' + booking.id;
        const upcoming = Date.parse(booking.startsAt) > Date.now();
        if (upcoming && booking.status === 'pending') {
            if (management()) actions.append(action('Підтвердити', async () => {
                await api(path + '/confirm', { method: 'POST' });
                await loadBookings();
            }, 'primary'));
            if (state.session.user.role !== 'manager') actions.append(action('Змінити час', async () => {
                const resource = await api('/api/resources/' + booking.resource.id);
                await openResource(resource, booking);
            }));
        }
        if (upcoming && booking.status !== 'cancelled') actions.append(action('Скасувати', async () => {
            if (!confirm('Скасувати це бронювання?')) return;
            await api(path, { method: 'DELETE' });
            await loadBookings();
        }));
        record.append(text, actions);
        return record;
    });
    $('booking-list').replaceChildren(...(records.length ? records : [el('p', 'Бронювань за цими умовами немає.', 'empty')]));
    showPage(data, 'booking-pagination', 'booking-page', 'book-prev', 'book-next');
}

async function loadNotices() {
    const rows = await api('/api/notices');
    $('notice-list').replaceChildren(...(rows.length
        ? rows.map(row => el('p', row.message, 'record')) : [el('p', 'Сповіщень ще немає.', 'empty')]));
}

async function loadUsers() {
    const data = await api('/api/admin/users?page=' + state.userPage);
    $('user-list').replaceChildren(...data.items.map(user => {
        const record = el('article', undefined, 'record');
        const text = el('div');
        text.append(el('h3', user.name), el('p', user.email));
        const select = el('select');
        select.setAttribute('aria-label', 'Роль користувача ' + user.name);
        for (const [key,label] of Object.entries(roles)) {
            const option = el('option', label);
            option.value = key;
            select.append(option);
        }
        select.value = user.role;
        select.disabled = state.session.user.id === user.id;
        select.addEventListener('change', () => handle(async () => {
            try {
                await api('/api/admin/users/' + user.id + '/role', { method: 'PUT', body: { role: select.value } });
                await loadUsers();
            } catch (error) {
                select.value = user.role;
                throw error;
            }
        }));
        record.append(text, select);
        return record;
    }));
    showPage(data, 'users-pagination', 'users-page', 'users-prev', 'users-next');
}

function on(id, event, handler, field) {
    $(id).addEventListener(event, e => handle(() => handler(e), field));
}
function submit(id, handler, field) {
    on(id, 'submit', async event => {
        event.preventDefault();
        const button = event.submitter;
        if (button) button.disabled = true;
        try { await handler(); } finally { if (button) button.disabled = false; }
    }, $(field));
}

for (const button of document.querySelectorAll('[data-close]'))
    button.addEventListener('click', () => button.closest('dialog').close());
for (const button of document.querySelectorAll('[data-view]'))
    button.addEventListener('click', () => handle(() => showView(button.dataset.view)));

on('account-action', 'click', async () => {
    if (!state.session) return openAuth();
    try { await api('/api/auth/logout', { method: 'POST' }); }
    catch (error) { if (error.status !== 401) throw error; }
    applySession(null);
    await showView('catalog');
});
on('toggle-auth', 'click', () => setAuthMode(!state.register));
submit('auth-form', async () => {
    const { email, password, name } = formData('auth-form');
    if (state.register) await api('/api/auth/register', { method: 'POST', body: { email, name, password } });
    applySession(await api('/api/auth/login', { method: 'POST', body: { email, password } }));
    $('auth-form').reset();
    $('auth-dialog').close();
    await loadCatalog();
}, 'auth-status');
on('new-resource', 'click', () => openEditor(null));
submit('edit-form', async () => {
    const { name, type, description, price, file } = formData('edit-form');
    if (file.size > 2 * 1024 * 1024) throw new ApiError(400, 'Фото має бути розміром до 2 МБ.');
    const resource = await api(state.editing ? resourceRoute(state.editing) : '/api/resources', {
        method: state.editing ? 'PUT' : 'POST',
        body: { name, type, description, hourlyPriceCents: Math.round(Number(price) * 100) }
    });
    state.editing = resource;
    if (file.size) {
        const multipart = new FormData();
        multipart.set('file', file);
        await api(resourceRoute(resource) + '/photo', { method: 'POST', body: multipart });
    }
    $('edit-dialog').close();
    await loadCatalog();
}, 'edit-status');
on('filters', 'submit', async e => { e.preventDefault(); state.page = 1; await loadCatalog(); });
on('prev', 'click', async () => { state.page--; await loadCatalog(); });
on('next', 'click', async () => { state.page++; await loadCatalog(); });
on('book-prev', 'click', async () => { state.bookPage--; await loadBookings(); });
on('book-next', 'click', async () => { state.bookPage++; await loadBookings(); });
on('users-prev', 'click', async () => { state.userPage--; await loadUsers(); });
on('users-next', 'click', async () => { state.userPage++; await loadUsers(); });
on('booking-status', 'change', async () => { state.bookPage = 1; await loadBookings(); });
on('reload-notices', 'click', loadNotices);
on('resource-dialog', 'close', () => {
    state.events?.close();
    state.events = null;
    state.selected = null;
});
on('availability-form', 'change', e => { if (e.target.name === 'day') return loadAvailability(); }, $('resource-status'));
on('currency', 'change', async () => {
    const current = state.selected;
    const currency = $('currency').value;
    $('resource-price').textContent = money(current.hourlyPriceCents / 100) + ' / год';
    if (currency === 'EUR') return;
    const quote = await api('/api/rates/' + currency);
    if (state.selected !== current || $('currency').value !== currency) return;
    $('resource-price').textContent += ' ≈ ' + money(quote.rate * current.hourlyPriceCents / 100, currency) + ' / год';
}, $('resource-status'));
on('details-login', 'click', () => { $('resource-dialog').close(); openAuth(); });
submit('book-form', async () => {
    const { startsAt, endsAt, note } = formData('book-form');
    const start = new Date(startsAt);
    const end = new Date(endsAt);
    if (!Number.isFinite(+start) || !Number.isFinite(+end) || start >= end)
        throw new ApiError(400, 'Час завершення має бути пізніше за початок.');
    const editing = state.editingBooking;
    await api(editing ? '/api/bookings/' + editing.id : '/api/bookings', {
        method: editing ? 'PUT' : 'POST',
        body: { resourceId: state.selected.id, startsAt: start.toISOString(), endsAt: end.toISOString(), note }
    });
    $('resource-dialog').close();
    state.bookPage = 1;
    $('booking-status').value = '';
    await showView('bookings');
    $('global-status').textContent = editing ? 'Зміни збережено.' : 'Бронювання створено.';
}, 'resource-status');
submit('review-form', async () => {
    const { rating, text } = formData('review-form');
    await api(resourceRoute() + '/reviews', { method: 'POST', body: { rating: Number(rating), text } });
    $('review-form').reset();
    $('review-status').textContent = '';
    await loadReviews();
}, 'review-status');

async function initialize() {
    applySession(null);
    const oauth = new URLSearchParams(location.search).get('oauth');
    if (oauth) history.replaceState(null, '', '/');
    if (oauth === 'complete') {
        await handle(async () => {
            const { token } = await api('/api/auth/github/csrf', { anonymous: true });
            applySession(await api('/api/auth/github/complete', { method: 'POST', csrf: token, anonymous: true }));
        });
    } else if (oauth === 'error') {
        $('global-status').textContent = 'Не вдалося увійти через GitHub.';
    }
    await Promise.all([
        handle(loadCatalog),
        handle(async () => { $('github-login').hidden = !(await api('/api/auth/methods')).github; })
    ]);
}
handle(initialize);
