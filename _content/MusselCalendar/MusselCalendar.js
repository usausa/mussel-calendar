const MOUSE_THRESHOLD = 4;
const TOUCH_THRESHOLD = 8;
const LONG_PRESS_DELAY = 400;
const EDGE_ZONE = 40;
const EDGE_SPEED = 16;
const SCROLL_MARGIN = 8;
const ANSWER_LIMIT = 60000;

const limited = (call, late) => {
    const timer = setTimeout(late, ANSWER_LIMIT);
    return call.finally(() => clearTimeout(timer));
};
const pad = (n) => String(n).padStart(2, '0');
const year = (d) => String(d.getUTCFullYear()).padStart(4, '0');
const utc = (fullYear, month, day) => {
    const d = new Date(0);
    d.setUTCFullYear(fullYear, month, day);
    return d;
};
const parse = (iso) => Date.parse(`${iso}Z`) / 60000;
export const format = (minutes) => {
    const d = new Date(minutes * 60000);
    return `${year(d)}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}T${pad(d.getUTCHours())}:${pad(d.getUTCMinutes())}:00`;
};
const dayStart = (date) => parse(`${date}T00:00:00`);
const dayDiff = (from, to) => Math.round((dayStart(to) - dayStart(from)) / 1440);
export const addDays = (date, days) => format(dayStart(date) + (days * 1440)).slice(0, 10);
export const addMonths = (date, months) => {
    const first = utc(Number(date.slice(0, 4)), Number(date.slice(5, 7)) - 1 + months, 1);
    const last = utc(first.getUTCFullYear(), first.getUTCMonth() + 1, 0).getUTCDate();
    return `${year(first)}-${pad(first.getUTCMonth() + 1)}-${pad(Math.min(Number(date.slice(8, 10)), last))}`;
};
export const targetOf = (cell, e) => {
    const date = stepOf(cell, e);
    if ((date !== null) && /^\d{4}-/.test(date) && (date >= '0001-01-01')) {
        return date;
    }
    return e.key === 'Home' ? '0001-01-01' : e.key === 'End' ? '9999-12-31' : null;
};
export const isMoveKey = (key) => MOVE_KEYS.includes(key);
export const neighborResource = (ids, current, step) => {
    const index = ids.indexOf(current);
    const next = index < 0 ? -1 : index + step;
    return (next >= 0) && (next < ids.length) ? ids[next] : null;
};
const dayIndexOf = (cell) => cell.cellIndex - (cell.parentElement?.querySelector('th') ? 1 : 0);
const stepOf = (cell, e) => {
    const date = cell.dataset.date;
    switch (e.key) {
        case 'ArrowLeft':
            return addDays(date, -1);
        case 'ArrowRight':
            return addDays(date, 1);
        case 'ArrowUp':
            return addDays(date, -7);
        case 'ArrowDown':
            return addDays(date, 7);
        case 'Home':
            return addDays(date, -dayIndexOf(cell));
        case 'End':
            return addDays(date, 6 - dayIndexOf(cell));
        case 'PageUp':
            return addMonths(date, e.shiftKey ? -12 : -1);
        case 'PageDown':
            return addMonths(date, e.shiftKey ? 12 : 1);
        default:
            return null;
    }
};
const contains = (rect, x, y) => (x >= rect.left) && (x < rect.right) && (y >= rect.top) && (y < rect.bottom);
const ARROW_KEYS = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'];
const MOVE_KEYS = [...ARROW_KEYS, 'Home', 'End', 'PageUp', 'PageDown'];
const anchorOf = (rect) => [rect.left, rect.top, rect.width, rect.height];
const preventDefault = (e) => e.preventDefault();
const THEME_NAMES = ['--mussel-calendar-range', '--mussel-calendar-range-border', '--mussel-font-family'];
const applyTheme = (element, theme) => {
    for (const [name, value] of theme) {
        element.style.setProperty(name, value);
    }
};

class Calendar {
    constructor(root, dotnet) {
        this.root = root;
        this.dotnet = dotnet;
        this.drag = null;
        this.pending = null;
        this.previews = [];
        this.frame = 0;
        this.settling = null;
        this.onPointerDown = (e) => this.pointerDown(e);
        this.onPointerMove = (e) => this.pointerMove(e);
        this.onPointerUp = (e) => this.pointerUp(e, true);
        this.onPointerCancel = (e) => this.pointerUp(e, false);
        this.onTouchStart = (e) => this.touchStart(e);
        this.onTouchMove = (e) => this.touchMove(e);
        this.onTouchEnd = (e) => this.touchEnd(e);
        this.onKeyDown = (e) => this.keyDown(e);
        this.onClick = (e) => this.clickRoot(e);
        this.onRootTouchMove = (e) => {
            if (this.drag && e.cancelable) {
                e.preventDefault();
            }
        };
        this.onWindowKeyDown = (e) => {
            if ((e.key === 'Escape') && this.drag) {
                e.preventDefault();
                if (this.pending) {
                    this.pending.canceled = true;
                }
                this.finish(false);
            }
        };
        root.addEventListener('pointerdown', this.onPointerDown);
        root.addEventListener('touchstart', this.onTouchStart, { passive: true });
        root.addEventListener('keydown', this.onKeyDown);
        root.addEventListener('click', this.onClick);
        root.addEventListener('touchmove', this.onRootTouchMove, { passive: false });
        this.lanes = 0;
        this.resizeObserver = new ResizeObserver(() => this.fit());
        this.resizeObserver.observe(root);
    }

    get slot() {
        return Number(this.root.dataset.slot) || 15;
    }

    get hourHeight() {
        return Number(this.root.dataset.hourHeight) || 48;
    }

    get defaultMinutes() {
        return Number(this.root.dataset.defaultMinutes) || 60;
    }

    get readOnly() {
        return this.root.dataset.readOnly === 'true';
    }

    scroll(hour) {
        const body = this.root.querySelector('.mc-body');
        if (body) {
            body.scrollTop = Math.max((hour * this.hourHeight) - SCROLL_MARGIN, 0);
        }
    }

    fit() {
        const week = this.root.querySelector('.mc-week');
        if ((this.root.dataset.fitLanes !== 'true') || !week) {
            return;
        }
        const style = getComputedStyle(week);
        const tracks = style.gridTemplateRows.split(' ').map(parseFloat);
        const gap = parseFloat(style.rowGap) || 0;
        if ((tracks.length < 3) || !(tracks[1] > 0)) {
            return;
        }
        const lanes = Math.max(1, Math.floor((week.clientHeight - tracks[0] - gap) / (tracks[1] + gap)));
        if (lanes !== this.lanes) {
            this.lanes = lanes;
            limited(this.dotnet.invokeMethodAsync('OnMonthLanes', lanes), () => {
                if (this.lanes === lanes) {
                    this.lanes = 0;
                    this.fit();
                }
            }).catch(() => {
                this.lanes = 0;
            });
        }
    }

    columnAt(x) {
        const columns = Array.from(this.root.querySelectorAll('.mc-column')).map((element) => ({ element, rect: element.getBoundingClientRect() }));
        if (columns.length === 0) {
            return null;
        }
        if (x < columns[0].rect.left) {
            return columns[0];
        }
        return columns.find((c) => (x >= c.rect.left) && (x < c.rect.right)) ?? columns[columns.length - 1];
    }

    cellAt(x, y) {
        for (const cell of this.root.querySelectorAll('.mc-cell')) {
            if (contains(cell.getBoundingClientRect(), x, y)) {
                return cell;
            }
        }
        return null;
    }

    zoneAt(x, y) {
        const allDay = this.root.querySelector('.mc-allday');
        if (allDay && contains(allDay.getBoundingClientRect(), x, y)) {
            return 'allday';
        }
        const body = this.root.querySelector('.mc-body');
        if (body && (y >= body.getBoundingClientRect().top)) {
            return 'time';
        }
        return this.root.querySelector('.mc-month') ? 'month' : null;
    }

    minuteIn(column, y, round) {
        const raw = (y - column.rect.top) / (this.hourHeight / 60);
        return Math.min(Math.max(round(raw / this.slot) * this.slot, 0), 1440);
    }

    timeAt(x, y, round) {
        const column = this.columnAt(x);
        return column ? { column, minutes: dayStart(column.element.dataset.date) + this.minuteIn(column, y, round) } : null;
    }

    itemOf(target) {
        const item = target instanceof Element ? target.closest('.mc-event[data-id], .mc-bar[data-id]') : null;
        return item && this.root.contains(item) ? item : null;
    }

    entryOf(target) {
        const entry = target instanceof Element ? target.closest('.mc-schedule-item[data-id]') : null;
        return entry && this.root.contains(entry) ? entry : null;
    }

    kindOf(target) {
        if (!(target instanceof Element) || target.closest('button')) {
            return null;
        }
        const handle = target.closest('.mc-resize');
        if (handle) {
            const item = this.itemOf(handle);
            return item ? { kind: 'resize', item } : null;
        }
        const item = this.itemOf(target);
        if (item) {
            return { kind: item.classList.contains('mc-event') ? 'move-time' : 'move-day', item };
        }
        if (this.readOnly) {
            return null;
        }
        if (target.closest('.mc-column')) {
            return { kind: 'create-time' };
        }
        return target.closest('.mc-cell') ? { kind: 'create-day' } : null;
    }

    keyDown(e) {
        const yearDay = e.target instanceof Element ? e.target.closest('.mc-year-day[data-date]') : null;
        if (yearDay && this.root.contains(yearDay)) {
            this.yearKeyDown(e, yearDay);
            return;
        }
        const entry = this.entryOf(e.target);
        if (entry) {
            if ((e.key === 'Enter') || (e.key === ' ')) {
                e.preventDefault();
                this.dotnet.invokeMethodAsync('OnItemClickAsync', entry.dataset.id, ...anchorOf(entry.getBoundingClientRect()), null).catch(() => { });
            }
            return;
        }
        const item = this.itemOf(e.target);
        if (!item) {
            return;
        }
        const busy = this.drag || this.settling;
        const id = item.dataset.id;
        if ((e.key === 'Enter') || (e.key === ' ')) {
            e.preventDefault();
            if (!busy) {
                this.dotnet.invokeMethodAsync('OnItemClickAsync', id, ...anchorOf(item.getBoundingClientRect()), item.dataset.resource ?? null).catch(() => { });
            }
            return;
        }
        if (!e.altKey) {
            return;
        }
        if (busy || (item.dataset.readOnly === 'true')) {
            if (ARROW_KEYS.includes(e.key)) {
                e.preventDefault();
            }
            return;
        }
        const resource = item.dataset.resource ?? null;
        let focus = resource;
        let call = null;
        if ((e.key === 'ArrowLeft') || (e.key === 'ArrowRight')) {
            const step = e.key === 'ArrowLeft' ? -1 : 1;
            if (e.shiftKey && (resource !== null)) {
                focus = neighborResource(this.resources(), resource, step);
                if ((focus === null) || this.root.querySelector(`[data-id="${CSS.escape(id)}"][data-resource="${CSS.escape(focus)}"]`)) {
                    e.preventDefault();
                    return;
                }
                call = this.dotnet.invokeMethodAsync('OnShiftAsync', id, 0, 0, resource, focus);
            } else {
                call = this.dotnet.invokeMethodAsync('OnStepAsync', id, step);
            }
        } else if (item.classList.contains('mc-event') && ((e.key === 'ArrowUp') || (e.key === 'ArrowDown'))) {
            const minutes = e.key === 'ArrowUp' ? -this.slot : this.slot;
            call = e.shiftKey ? this.dotnet.invokeMethodAsync('OnExtendAsync', id, minutes) : this.dotnet.invokeMethodAsync('OnShiftAsync', id, 0, minutes, null, null);
        }
        if (call) {
            e.preventDefault();
            this.settle(call, id, focus);
        }
    }

    resources() {
        const ids = [];
        for (const head of this.root.querySelectorAll('.mc-resource-head[data-resource]')) {
            if (!ids.includes(head.dataset.resource)) {
                ids.push(head.dataset.resource);
            }
        }
        return ids;
    }

    yearKeyDown(e, cell) {
        if (e.altKey || e.ctrlKey || e.metaKey) {
            return;
        }
        if ((e.key === 'Enter') || (e.key === ' ')) {
            e.preventDefault();
            this.dotnet.invokeMethodAsync('OnDayClickAsync', cell.dataset.date).catch(() => { });
            return;
        }
        const date = targetOf(cell, e);
        if (!date) {
            if (isMoveKey(e.key)) {
                e.preventDefault();
            }
            return;
        }
        e.preventDefault();
        const next = this.root.querySelector(`.mc-year-day[data-date="${date}"]`);
        if (!next) {
            return;
        }
        next.focus();
        this.dotnet.invokeMethodAsync('OnYearFocus', date).catch(() => { });
    }

    pointerDown(e) {
        if (this.drag || this.pending || this.settling || (e.pointerType === 'touch') || (e.button !== 0)) {
            return;
        }
        const found = this.kindOf(e.target);
        if (!found) {
            return;
        }
        if (!found.item) {
            e.preventDefault();
        }
        this.pending = { ...found, x: e.clientX, y: e.clientY, pointerId: e.pointerId, touch: false };
        window.addEventListener('pointermove', this.onPointerMove, true);
        window.addEventListener('pointerup', this.onPointerUp, true);
        window.addEventListener('pointercancel', this.onPointerCancel, true);
        document.addEventListener('selectstart', preventDefault, true);
        document.addEventListener('dragstart', preventDefault, true);
    }

    removePointer() {
        window.removeEventListener('pointermove', this.onPointerMove, true);
        window.removeEventListener('pointerup', this.onPointerUp, true);
        window.removeEventListener('pointercancel', this.onPointerCancel, true);
        document.removeEventListener('selectstart', preventDefault, true);
        document.removeEventListener('dragstart', preventDefault, true);
    }

    pointerMove(e) {
        if (!this.pending || (e.pointerId !== this.pending.pointerId)) {
            return;
        }
        if ((e.pointerType === 'mouse') && ((e.buttons & 1) === 0)) {
            this.pointerUp(e, true);
            return;
        }
        if (!this.drag && !this.pending.canceled && (Math.hypot(e.clientX - this.pending.x, e.clientY - this.pending.y) >= MOUSE_THRESHOLD)) {
            this.begin();
        }
        if (this.drag) {
            this.drag.x = e.clientX;
            this.drag.y = e.clientY;
            this.update();
        }
    }

    pointerUp(e, commit) {
        if (!this.pending || (e.pointerId !== this.pending.pointerId)) {
            return;
        }
        this.removePointer();
        const pending = this.pending;
        this.pending = null;
        if (this.drag) {
            this.drag.x = e.clientX;
            this.drag.y = e.clientY;
            this.suppressClick();
            this.finish(commit);
        } else if (pending.canceled) {
            this.suppressClick();
        } else if (commit) {
            this.click(pending);
        }
    }

    touchStart(e) {
        if (this.drag || this.pending || this.settling || (e.touches.length !== 1)) {
            return;
        }
        const found = this.kindOf(e.target);
        if (!found) {
            return;
        }
        const touch = e.touches[0];
        this.pending = { ...found, x: touch.clientX, y: touch.clientY, touchId: touch.identifier, touch: true, timer: 0 };
        this.pending.timer = setTimeout(() => {
            if (this.pending && !this.drag) {
                this.begin();
            }
        }, LONG_PRESS_DELAY);
        document.addEventListener('touchmove', this.onTouchMove, { passive: false });
        document.addEventListener('touchend', this.onTouchEnd, { passive: false });
        document.addEventListener('touchcancel', this.onTouchEnd, { passive: false });
        document.addEventListener('contextmenu', preventDefault, true);
    }

    touchOf(e) {
        return Array.from(e.changedTouches).find((t) => t.identifier === this.pending?.touchId);
    }

    touchMove(e) {
        const touch = this.touchOf(e);
        if (!touch) {
            return;
        }
        if (this.drag) {
            e.preventDefault();
            this.drag.x = touch.clientX;
            this.drag.y = touch.clientY;
            if (Math.hypot(touch.clientX - this.drag.originX, touch.clientY - this.drag.originY) > TOUCH_THRESHOLD) {
                this.drag.moved = true;
            }
            this.update();
        } else if (Math.hypot(touch.clientX - this.pending.x, touch.clientY - this.pending.y) > TOUCH_THRESHOLD) {
            this.clearTouch();
        }
    }

    touchEnd(e) {
        const touch = this.touchOf(e);
        if (!touch) {
            return;
        }
        const pending = this.pending;
        const dragging = !!this.drag;
        if (dragging) {
            this.drag.x = touch.clientX;
            this.drag.y = touch.clientY;
        }
        this.clearTouch();
        if (e.cancelable) {
            e.preventDefault();
        }
        if (dragging) {
            this.finish(e.type === 'touchend');
        } else if ((e.type === 'touchend') && !pending.canceled) {
            this.click(pending);
        }
    }

    clearTouch() {
        if (this.pending?.touch) {
            clearTimeout(this.pending.timer);
            this.pending = null;
        }
        document.removeEventListener('touchmove', this.onTouchMove, { passive: false });
        document.removeEventListener('touchend', this.onTouchEnd, { passive: false });
        document.removeEventListener('touchcancel', this.onTouchEnd, { passive: false });
        document.removeEventListener('contextmenu', preventDefault, true);
    }

    begin() {
        const p = this.pending;
        if (p.item?.dataset.readOnly === 'true') {
            if (!p.touch) {
                p.canceled = true;
            }
            return;
        }
        const d = { kind: p.kind, item: p.item, x: p.x, y: p.y, originX: p.x, originY: p.y, moved: !p.touch, result: null, from: p.item?.dataset.resource ?? null };
        if (p.item) {
            d.id = p.item.dataset.id;
            d.start = p.item.dataset.start ? parse(p.item.dataset.start) : null;
            d.end = p.item.dataset.end ? parse(p.item.dataset.end) : null;
        }
        if (d.kind === 'move-time') {
            const at = this.timeAt(p.x, p.y, (v) => v);
            d.grab = at ? at.minutes - d.start : 0;
        } else if (d.kind === 'move-day') {
            d.grabDate = this.cellAt(p.x, p.y)?.dataset.date ?? null;
        } else if (d.kind === 'create-time') {
            d.anchor = this.timeAt(p.x, p.y, Math.floor);
        } else if (d.kind === 'create-day') {
            const cell = this.cellAt(p.x, p.y);
            d.anchorDate = cell?.dataset.date ?? null;
            d.anchorResource = cell?.dataset.resource ?? null;
        } else if (d.kind === 'resize') {
            d.column = this.columnAt(p.item.getBoundingClientRect().left + 1);
        }
        const style = getComputedStyle(this.root);
        d.theme = THEME_NAMES.map((name) => [name, style.getPropertyValue(name)]);
        for (const element of this.previews) {
            applyTheme(element, d.theme);
        }
        this.drag = d;
        if (d.id) {
            this.dim(d.id, true);
        }
        document.body.style.userSelect = 'none';
        window.addEventListener('keydown', this.onWindowKeyDown, true);
        this.frame = requestAnimationFrame(() => this.tick());
        this.update();
    }

    dim(id, value) {
        for (const element of this.root.querySelectorAll(`[data-id="${CSS.escape(id)}"]`)) {
            element.classList.toggle('mc-dragging', value);
        }
    }

    tick() {
        const d = this.drag;
        if (!d) {
            return;
        }
        const body = this.root.querySelector('.mc-body');
        const zone = this.zoneAt(d.x, d.y);
        const scrollable = (d.kind === 'create-time') || (d.kind === 'resize') || ((d.kind === 'move-time') && (zone !== 'allday')) || ((d.kind === 'move-day') && (zone === 'time'));
        if (body && scrollable && d.moved) {
            const rect = body.getBoundingClientRect();
            if ((d.x >= rect.left) && (d.x <= rect.right)) {
                const delta = d.y < rect.top + EDGE_ZONE ? -EDGE_SPEED : d.y > rect.bottom - EDGE_ZONE ? EDGE_SPEED : 0;
                if (delta !== 0) {
                    const before = body.scrollTop;
                    body.scrollTop += delta;
                    if (body.scrollTop !== before) {
                        this.update();
                    }
                }
            }
        }
        this.frame = requestAnimationFrame(() => this.tick());
    }

    update() {
        const d = this.drag;
        const zone = this.zoneAt(d.x, d.y);
        if ((d.kind === 'create-time') && d.anchor) {
            d.anchor.column.rect = d.anchor.column.element.getBoundingClientRect();
            const minutes = this.minuteIn(d.anchor.column, d.y, Math.floor);
            const base = dayStart(d.anchor.column.element.dataset.date);
            const anchor = d.anchor.minutes - base;
            const start = Math.min(anchor, minutes);
            const end = Math.min(Math.max(anchor, minutes) + this.slot, 1440);
            d.result = { start: base + start, end: base + end, allDay: false, resource: d.anchor.column.element.dataset.resource ?? null };
            this.showTime(d.anchor.column, start, end, null);
        } else if ((d.kind === 'create-day') && d.anchorDate) {
            const date = this.cellAt(d.x, d.y)?.dataset.date ?? d.anchorDate;
            const reverse = dayDiff(d.anchorDate, date) < 0;
            const first = reverse ? date : d.anchorDate;
            const last = reverse ? d.anchorDate : date;
            d.result = { start: dayStart(first), end: dayStart(addDays(last, 1)), allDay: true, resource: d.anchorResource };
            this.showDays(first, addDays(last, 1), d.anchorResource);
        } else if (d.kind === 'move-time') {
            if (zone === 'allday') {
                const cell = this.cellAt(d.x, d.y);
                const date = cell?.dataset.date;
                if (date) {
                    const resource = cell.dataset.resource ?? null;
                    d.result = { start: dayStart(date), end: dayStart(addDays(date, 1)), allDay: true, resource };
                    this.showDays(date, addDays(date, 1), resource);
                }
                return;
            }
            const at = this.timeAt(d.x, d.y, (v) => v);
            if (!at) {
                return;
            }
            const base = dayStart(at.column.element.dataset.date);
            const start = base + (Math.round((at.minutes - d.grab - base) / this.slot) * this.slot);
            const length = d.end - d.start;
            d.result = { start, end: start + length, allDay: false, resource: at.column.element.dataset.resource ?? null };
            this.showTime(at.column, start - base, Math.min(start - base + length, 1440), d.item);
        } else if (d.kind === 'move-day') {
            if (zone === 'time') {
                const at = this.timeAt(d.x, d.y, Math.floor);
                if (at) {
                    const length = d.start === null ? this.defaultMinutes : d.end - d.start;
                    d.result = { start: at.minutes, end: at.minutes + length, allDay: false, convert: true, resource: at.column.element.dataset.resource ?? null };
                    const base = dayStart(at.column.element.dataset.date);
                    this.showTime(at.column, at.minutes - base, Math.min(at.minutes - base + length, 1440), d.item);
                }
                return;
            }
            const cell = this.cellAt(d.x, d.y);
            const date = cell?.dataset.date;
            if (date && d.grabDate) {
                const shift = dayDiff(d.grabDate, date);
                const first = d.item.dataset.first;
                const days = Number(d.item.dataset.days) || 1;
                const resource = cell.dataset.resource ?? null;
                d.result = { shift, resource };
                this.showDays(addDays(first, shift), addDays(first, shift + days), resource);
            }
        } else if ((d.kind === 'resize') && d.column) {
            d.column.rect = d.column.element.getBoundingClientRect();
            const base = dayStart(d.column.element.dataset.date);
            const end = Math.max(base + this.minuteIn(d.column, d.y, Math.ceil), d.start + this.slot);
            d.result = { start: d.start, end, allDay: false };
            this.showTime(d.column, Math.max(d.start - base, 0), end - base, d.item);
        }
    }

    preview(index, item) {
        while (this.previews.length <= index) {
            const element = document.createElement('div');
            element.className = 'mc-preview';
            element.setAttribute('aria-hidden', 'true');
            if (this.drag) {
                applyTheme(element, this.drag.theme);
            }
            document.body.appendChild(element);
            this.previews.push(element);
        }
        const element = this.previews[index];
        element.style.display = 'block';
        element.classList.toggle('mc-preview-range', !item);
        const style = item ? getComputedStyle(item) : null;
        element.style.backgroundColor = style?.backgroundColor ?? '';
        element.style.backgroundImage = style?.backgroundImage ?? '';
        element.style.color = style?.color ?? '';
        element.style.textDecorationLine = style?.textDecorationLine ?? '';
        element.style.setProperty('--mc-preview-edge', (style && (style.boxShadow !== 'none')) ? style.boxShadow : '');
        element.textContent = item ? (item.querySelector('.mc-event-title, .mc-bar-title')?.textContent ?? '') : '';
        return element;
    }

    hidePreviews(from) {
        for (let i = from; i < this.previews.length; i++) {
            this.previews[i].style.display = 'none';
        }
    }

    showTime(column, start, end, item) {
        const body = this.root.querySelector('.mc-body').getBoundingClientRect();
        const ppm = this.hourHeight / 60;
        const top = Math.max(column.rect.top + (start * ppm), body.top);
        const bottom = Math.min(column.rect.top + (end * ppm), body.bottom);
        const element = this.preview(0, item);
        Object.assign(element.style, {
            left: `${column.rect.left + 1}px`,
            top: `${top}px`,
            width: `${column.rect.width - 4}px`,
            height: `${Math.max(bottom - top, 0)}px`
        });
        this.hidePreviews(1);
    }

    showDays(first, end, resource = null) {
        const rows = new Map();
        for (const cell of this.root.querySelectorAll('.mc-cell')) {
            const date = cell.dataset.date;
            if ((dayDiff(first, date) < 0) || (dayDiff(date, end) <= 0) || ((resource !== null) && (cell.dataset.resource !== resource))) {
                continue;
            }
            const rect = cell.getBoundingClientRect();
            const key = resource === null ? Math.round(rect.top) : `${Math.round(rect.top)}:${Math.round(rect.left)}`;
            const row = rows.get(key);
            if (row) {
                row.left = Math.min(row.left, rect.left);
                row.right = Math.max(row.right, rect.right);
            } else {
                rows.set(key, { left: rect.left, right: rect.right, top: rect.top, bottom: rect.bottom });
            }
        }
        let index = 0;
        for (const row of rows.values()) {
            Object.assign(this.preview(index, null).style, {
                left: `${row.left}px`,
                top: `${row.top}px`,
                width: `${row.right - row.left}px`,
                height: `${row.bottom - row.top}px`
            });
            index++;
        }
        this.hidePreviews(index);
    }

    finish(commit) {
        const d = this.drag;
        this.drag = null;
        cancelAnimationFrame(this.frame);
        window.removeEventListener('keydown', this.onWindowKeyDown, true);
        document.body.style.userSelect = '';
        const r = d?.result;
        let call = null;
        if (commit && d && !d.moved) {
            this.restore();
            this.click({ kind: d.kind, item: d.item, x: d.x, y: d.y });
            return;
        }
        if (commit && r) {
            if ((d.kind === 'create-time') || (d.kind === 'create-day')) {
                const rect = this.previews[0]?.getBoundingClientRect() ?? new DOMRect(d.x, d.y, 0, 0);
                this.dotnet.invokeMethodAsync('OnSelectAsync', format(r.start), format(r.end), r.allDay, ...anchorOf(rect), r.resource ?? null).catch(() => { });
            } else if ((d.kind === 'move-day') && !r.convert) {
                if (r.shift || ((r.resource ?? null) !== d.from)) {
                    call = this.dotnet.invokeMethodAsync('OnShiftAsync', d.id, r.shift, 0, d.from, r.resource ?? null);
                }
            } else if (d.kind === 'resize') {
                if (r.end !== d.end) {
                    call = this.dotnet.invokeMethodAsync('OnResizeAsync', d.id, format(r.end));
                }
            } else if ((r.start !== d.start) || (r.end !== d.end) || r.allDay || r.convert || ((r.resource ?? null) !== d.from)) {
                const keepsLength = (d.start !== null) && !r.allDay;
                call = this.dotnet.invokeMethodAsync('OnMoveAsync', d.id, format(r.start), keepsLength ? null : format(r.end), r.allDay, d.from, r.resource ?? null);
            }
        }
        if (call) {
            this.settle(call, null);
        } else {
            this.restore();
        }
    }

    settle(call, focusId, focusResource = null) {
        const state = { done: false, observer: null };
        this.settling = state;
        const end = () => {
            if (state.done) {
                return;
            }
            state.done = true;
            state.observer.disconnect();
            if (this.settling === state) {
                this.settling = null;
            }
            this.restore();
            if (focusId) {
                const selector = `[data-id="${CSS.escape(focusId)}"]`;
                const element = ((focusResource !== null) && this.root.querySelector(`${selector}[data-resource="${CSS.escape(focusResource)}"]`)) || this.root.querySelector(selector);
                element?.focus({ preventScroll: true });
            }
        };
        state.observer = new MutationObserver(end);
        state.observer.observe(this.root, { childList: true, subtree: true, attributes: true, attributeFilter: ['style', 'data-start', 'data-end'] });
        limited(call, end).then(end, end);
    }

    restore() {
        this.hidePreviews(0);
        for (const element of this.root.querySelectorAll('.mc-dragging')) {
            element.classList.remove('mc-dragging');
        }
    }

    click(pending) {
        if (!pending) {
            return;
        }
        if (pending.item) {
            this.dotnet.invokeMethodAsync('OnItemClickAsync', pending.item.dataset.id, ...anchorOf(pending.item.getBoundingClientRect()), pending.item.dataset.resource ?? null).catch(() => { });
            return;
        }
        if (pending.kind === 'create-time') {
            const at = this.timeAt(pending.x, pending.y, Math.floor);
            if (at) {
                const ppm = this.hourHeight / 60;
                const top = at.column.rect.top + ((at.minutes - dayStart(at.column.element.dataset.date)) * ppm);
                this.dotnet.invokeMethodAsync('OnSelectAsync', format(at.minutes), format(at.minutes + this.defaultMinutes), false, at.column.rect.left, top, at.column.rect.width, this.defaultMinutes * ppm, at.column.element.dataset.resource ?? null).catch(() => { });
            }
        } else if (pending.kind === 'create-day') {
            const cell = this.cellAt(pending.x, pending.y);
            if (cell) {
                const date = cell.dataset.date;
                this.dotnet.invokeMethodAsync('OnSelectAsync', `${date}T00:00:00`, `${addDays(date, 1)}T00:00:00`, true, ...anchorOf(cell.getBoundingClientRect()), cell.dataset.resource ?? null).catch(() => { });
            }
        }
    }

    clickRoot(e) {
        const entry = this.entryOf(e.target);
        if (entry) {
            e.preventDefault();
            this.dotnet.invokeMethodAsync('OnItemClickAsync', entry.dataset.id, ...anchorOf(entry.getBoundingClientRect()), null).catch(() => { });
            return;
        }
        const more = e.target instanceof Element ? e.target.closest('.mc-more') : null;
        if (!more || !this.root.contains(more)) {
            return;
        }
        e.preventDefault();
        this.dotnet.invokeMethodAsync('OnMoreClickAsync', more.dataset.date, ...anchorOf(more.getBoundingClientRect())).catch(() => { });
    }

    suppressClick() {
        const onClick = (e) => {
            e.preventDefault();
            e.stopPropagation();
        };
        window.addEventListener('click', onClick, true);
        setTimeout(() => window.removeEventListener('click', onClick, true), 0);
    }

    dispose() {
        if (this.drag) {
            this.finish(false);
        }
        this.settling?.observer?.disconnect();
        this.settling = null;
        this.clearTouch();
        this.pending = null;
        this.removePointer();
        this.root.removeEventListener('pointerdown', this.onPointerDown);
        this.root.removeEventListener('touchstart', this.onTouchStart, { passive: true });
        this.root.removeEventListener('keydown', this.onKeyDown);
        this.root.removeEventListener('click', this.onClick);
        this.root.removeEventListener('touchmove', this.onRootTouchMove, { passive: false });
        this.resizeObserver.disconnect();
        for (const element of this.previews) {
            element.remove();
        }
        this.previews = [];
        delete this.root.dataset.attached;
    }
}

class MiniMonth {
    constructor(root, dotnet) {
        this.root = root;
        this.dotnet = dotnet;
        this.onKeyDown = (e) => this.keyDown(e);
        root.addEventListener('keydown', this.onKeyDown);
    }

    keyDown(e) {
        const cell = e.target instanceof Element ? e.target.closest('td[data-date]') : null;
        if (!cell || !this.root.contains(cell) || e.altKey || e.ctrlKey || e.metaKey) {
            return;
        }
        if ((e.key === 'Enter') || (e.key === ' ')) {
            e.preventDefault();
            this.dotnet.invokeMethodAsync('OnSelectDateAsync', cell.dataset.date).catch(() => { });
            return;
        }
        const date = targetOf(cell, e);
        if (!date) {
            if (isMoveKey(e.key)) {
                e.preventDefault();
            }
            return;
        }
        e.preventDefault();
        this.root.querySelector(`td[data-date="${date}"]:not(.mm-outside)`)?.focus();
        this.dotnet.invokeMethodAsync('OnFocusDateAsync', date).catch(() => { });
    }

    focus() {
        this.root.querySelector('td[tabindex="0"]')?.focus();
    }

    dispose() {
        this.root.removeEventListener('keydown', this.onKeyDown);
        delete this.root.dataset.attached;
    }
}

export function attach(root, dotnet, scrollHour) {
    const calendar = new Calendar(root, dotnet);
    calendar.scroll(scrollHour);
    return {
        scroll: (hour) => calendar.scroll(hour),
        fit: () => calendar.fit(),
        ready: () => {
            root.dataset.attached = '';
        },
        dispose: () => calendar.dispose()
    };
}

export function attachMiniMonth(root, dotnet) {
    const miniMonth = new MiniMonth(root, dotnet);
    return {
        focus: () => miniMonth.focus(),
        ready: () => {
            root.dataset.attached = '';
        },
        dispose: () => miniMonth.dispose()
    };
}
