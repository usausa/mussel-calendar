const MOUSE_THRESHOLD = 4;
const TOUCH_THRESHOLD = 8;
const MOUSE_EDGE = 6;
const TOUCH_EDGE = 12;
const LONG_PRESS_DELAY = 400;
const LATE_MOVE_WAIT = 100;
const EDGE_ZONE = 40;
const EDGE_SPEED = 16;
const SCROLL_MARGIN = 8;
const ANSWER_LIMIT = 60000;
const RETURN_DURATION = 200;
const TICKS_PER_MINUTE = 600000000;

const calendars = new Map();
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
    const d = new Date(Math.round(minutes * 60000));
    return `${year(d)}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}T${pad(d.getUTCHours())}:${pad(d.getUTCMinutes())}:${pad(d.getUTCSeconds())}`;
};
const dayStart = (date) => parse(`${date}T00:00:00`);
const dayDiff = (from, to) => Math.round((dayStart(to) - dayStart(from)) / 1440);
export const addDays = (date, days) => format(dayStart(date) + (days * 1440)).slice(0, 10);
export const addMonths = (date, months) => {
    const first = utc(Number(date.slice(0, 4)), Number(date.slice(5, 7)) - 1 + months, 1);
    const last = utc(first.getUTCFullYear(), first.getUTCMonth() + 1, 0).getUTCDate();
    return `${year(first)}-${pad(first.getUTCMonth() + 1)}-${pad(Math.min(Number(date.slice(8, 10)), last))}`;
};
export const targetOf = (cell, e, from = cell.dataset.date) => {
    const date = stepOf(cell, e, from);
    if ((date !== null) && /^\d{4}-/.test(date) && (date >= '0001-01-01')) {
        return date;
    }
    return e.key === 'Home' ? '0001-01-01' : e.key === 'End' ? '9999-12-31' : null;
};
export const isMoveKey = (key) => MOVE_KEYS.includes(key);
export const minutesOf = (ticks) => (/^\d+$/.test(ticks ?? '') && (Number(ticks) > 0) ? Number(ticks) / TICKS_PER_MINUTE : null);
export const edgeAt = (offset, length, width) => {
    const edge = Math.min(width, length / 3);
    return offset < edge ? 'start' : offset >= length - edge ? 'end' : null;
};
export const moveBySlots = (from, distance, slot) => from + (Math.round(distance / slot) * slot);
const within = (value, low, high) => Math.max(Math.min(value, high), low);
export const placeIn = (minute, length, first, last, from = first) => within(minute, Math.min(first, from), Math.max(last, from + length) - length);
export const placeInDay = (minute, length, slot, from = 0) => within(minute, Math.min(slot - length, 0, from), Math.max((Math.ceil(1440 / slot) - 1) * slot, from));
export const wholeDays = (minutes) => Math.max(Math.ceil(minutes / 1440), 1);
const ITEM_SELECTOR = '[data-id]';
const afterLongPress = (run) => setTimeout(() => setTimeout(run, LATE_MOVE_WAIT), LONG_PRESS_DELAY - LATE_MOVE_WAIT);
const holdsAnItem = (node) => !!(node.matches?.(ITEM_SELECTOR) || node.querySelector?.(ITEM_SELECTOR));
export const changesAnItem = (records) => records.some((r) => (r.target.closest(ITEM_SELECTOR) !== null) || ((r.type === 'childList') && [...r.addedNodes, ...r.removedNodes].some(holdsAnItem)));
export const neighborResource = (ids, current, step) => {
    const index = ids.indexOf(current);
    const next = index < 0 ? -1 : index + step;
    return (next >= 0) && (next < ids.length) ? ids[next] : null;
};
export const outsideOf = (spans, top, bottom) => {
    let above = 0;
    let below = 0;
    for (const [start, end] of spans) {
        if (end <= top) {
            above++;
        } else if (start >= bottom) {
            below++;
        }
    }
    return [above, below];
};
export const nearestOutside = (spans, top, bottom, up) => {
    let nearest = null;
    for (const span of spans) {
        const nearer = up
            ? (span[1] <= top) && ((nearest === null) || (span[1] > nearest[1]) || ((span[1] === nearest[1]) && (span[0] < nearest[0])))
            : (span[0] >= bottom) && ((nearest === null) || (span[0] < nearest[0]) || ((span[0] === nearest[0]) && (span[1] > nearest[1])));
        if (nearer) {
            nearest = span;
        }
    }
    return nearest;
};
export const revealOf = ([start, end], height, up, margin) => Math.max(up ? start - margin : Math.min(end + margin - height, start - margin), 0);
export const needsMore = (scrollHeight, scrollTop, clientHeight) => scrollHeight - scrollTop - clientHeight < clientHeight;
const showCount = (mark, count) => {
    const text = count > 0 ? String(count) : null;
    if (!mark || (mark.getAttribute('data-count') === text)) {
        return;
    }
    if (text === null) {
        mark.removeAttribute('data-count');
    } else {
        mark.setAttribute('data-count', text);
    }
};
const viewOf = (body) => {
    const top = body.scrollTop;
    return { top, bottom: top + body.clientHeight, offset: top - body.getBoundingClientRect().top - body.clientTop };
};
const outsideCount = (mark) => Number(mark?.dataset.outside) || 0;
const spansOf = (column, offset) => Array.from(column.querySelectorAll(':scope > .mc-event'), (item) => {
    const rect = item.getBoundingClientRect();
    return [rect.top + offset, rect.bottom + offset];
});
export const markColumns = (body) => {
    if (!body.querySelector('.mc-mark')) {
        return;
    }
    const view = viewOf(body);
    for (const column of body.querySelectorAll('.mc-column')) {
        const [above, below] = outsideOf(spansOf(column, view.offset), view.top, view.bottom);
        const up = column.querySelector(':scope > .mc-mark-up');
        const down = column.querySelector(':scope > .mc-mark-down');
        showCount(up, above + outsideCount(up));
        showCount(down, below + outsideCount(down));
    }
};
const dayIndexOf = (cell) => cell.cellIndex - (cell.parentElement?.querySelector('th') ? 1 : 0);
const stepOf = (cell, e, date) => {
    const index = () => (((dayIndexOf(cell) + dayDiff(cell.dataset.date, date)) % 7) + 7) % 7;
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
            return addDays(date, -index());
        case 'End':
            return addDays(date, 6 - index());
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
const markPen = (e) => {
    if (e.pointerType === 'pen') {
        e.currentTarget.toggleAttribute('data-pen', e.type === 'pointerenter');
    }
};
const THEME_NAMES = ['--mussel-calendar-range', '--mussel-calendar-range-border', '--mussel-calendar-event', '--mussel-calendar-event-text', '--mussel-font-family'];
const GHOST_NAMES = ['--mussel-calendar-event', '--mussel-calendar-event-text', '--mussel-calendar-lane-height', '--mussel-font-family'];
const themeOf = (element, names) => {
    const style = getComputedStyle(element);
    return names.map((name) => [name, style.getPropertyValue(name)]);
};
const applyTheme = (element, theme) => {
    for (const [name, value] of theme) {
        element.style.setProperty(name, value);
    }
};
const zoneOf = () => ({ id: Intl.DateTimeFormat().resolvedOptions().timeZone ?? null, offset: -new Date().getTimezoneOffset() });
const putOnTop = (element) => {
    document.body.append(element);
    if (typeof element.showPopover === 'function') {
        element.popover = 'manual';
        element.showPopover();
    }
};
const lookOf = (item) => {
    const style = getComputedStyle(item);
    const { backgroundColor, backgroundImage, color, textDecorationLine, boxShadow } = style;
    const outline = boxShadow === 'none' ? '' : `inset 0 0 0 1px ${style.getPropertyValue('--mc-edge')}`;
    return { title: item.querySelector('.mc-event-title, .mc-bar-title')?.textContent, style: { backgroundColor, backgroundImage, color, textDecorationLine, outline } };
};
const returnGhost = (ghost, source, from) => {
    const rect = source.isConnected ? source.getBoundingClientRect() : null;
    if (!rect || (rect.width === 0) || (rect.height === 0) || matchMedia('(prefers-reduced-motion: reduce)').matches) {
        ghost.remove();
        return;
    }
    ghost.hidden = false;
    const x = rect.left + (rect.width / 2) - from.x;
    const y = rect.top + (rect.height / 2) - from.y;
    const animation = ghost.animate([{ translate: '0 0' }, { translate: `${x}px ${y}px` }], { duration: RETURN_DURATION, easing: 'ease-out' });
    const remove = () => ghost.remove();
    animation.onfinish = remove;
    animation.oncancel = remove;
};
const viewAt = (x, y) => {
    const root = document.elementFromPoint(x, y)?.closest('.mussel-calendar');
    const view = root ? calendars.get(root) : null;
    return view?.accepts() ? view : null;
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
        this.external = null;
        this.externalFrame = 0;
        this.theme = null;
        this.extending = false;
        this.closed = false;
        this.onScroll = (e) => this.scrolled(e);
        this.onPointerDown = (e) => this.pointerDown(e);
        this.onPointerMove = (e) => this.pointerMove(e);
        this.onPointerUp = (e) => this.pointerUp(e, true);
        this.onPointerCancel = (e) => this.pointerUp(e, false);
        this.onTouchStart = (e) => this.touchStart(e);
        this.onTouchMove = (e) => this.touchMove(e);
        this.onTouchEnd = (e) => this.touchEnd(e);
        this.onKeyDown = (e) => this.keyDown(e);
        this.onClick = (e) => this.clickRoot(e);
        this.onBlur = () => this.blurred();
        this.onRootTouchMove = (e) => {
            if (this.drag && e.cancelable) {
                e.preventDefault();
            }
        };
        this.onWindowKeyDown = (e) => {
            if ((e.key === 'Escape') && this.drag) {
                e.preventDefault();
                this.cancel();
            }
        };
        this.onWindowScroll = () => this.update();
        root.addEventListener('pointerdown', this.onPointerDown);
        root.addEventListener('touchstart', this.onTouchStart, { passive: true });
        root.addEventListener('keydown', this.onKeyDown);
        root.addEventListener('click', this.onClick);
        root.addEventListener('touchmove', this.onRootTouchMove, { passive: false });
        root.addEventListener('pointerenter', markPen);
        root.addEventListener('pointerleave', markPen);
        root.addEventListener('scroll', this.onScroll, true);
        window.addEventListener('blur', this.onBlur);
        this.lanes = 0;
        this.watching = 0;
        this.resizeObserver = new ResizeObserver(() => {
            this.showHours();
            this.fit();
            this.mark();
            this.more();
        });
        this.resizeObserver.observe(root);
        this.observer = new MutationObserver(() => this.watch());
        this.observer.observe(root, { childList: true, subtree: true, attributes: true, attributeFilter: ['style', 'data-outside', 'data-start-hour', 'data-end-hour', 'data-more'] });
        this.shownBody = null;
        this.shownHours = '';
        this.showHours();
        calendars.set(root, this);
    }

    get slot() {
        const minutes = Number(this.root.dataset.slot);
        return minutes > 0 ? minutes : 15;
    }

    get hourHeight() {
        const height = Number(this.root.dataset.hourHeight);
        return height > 0 ? height : 48;
    }

    get firstMinute() {
        return Number(this.root.dataset.startHour) * 60;
    }

    get lastMinute() {
        return Number(this.root.dataset.endHour) * 60;
    }

    get hidesHours() {
        return (this.firstMinute > 0) || (this.lastMinute < 1440);
    }

    get defaultMinutes() {
        const minutes = Number(this.root.dataset.defaultMinutes);
        return minutes > 0 ? minutes : 60;
    }

    get readOnly() {
        return this.root.dataset.readOnly === 'true';
    }

    accepts() {
        return (this.root.dataset.drop === 'true') && !this.readOnly && !this.drag && !this.pending && !this.settling && !!this.root.querySelector('.mc-column, .mc-cell');
    }

    showHours() {
        const { scrollHour, startHour, endHour } = this.root.dataset;
        const body = scrollHour ? this.root.querySelector('.mc-body') : null;
        const hours = `${startHour}-${endHour}`;
        if (body && ((body !== this.shownBody) || (hours !== this.shownHours))) {
            if (body.clientHeight === 0) {
                return;
            }
            body.scrollTop = Math.max(((scrollHour - startHour) * this.hourHeight) - SCROLL_MARGIN, 0);
        }
        this.shownBody = body;
        this.shownHours = hours;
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

    watch() {
        this.showHours();
        if (this.watching === 0) {
            this.watching = requestAnimationFrame(() => {
                this.watching = 0;
                this.mark();
                this.more();
            });
        }
    }

    scrolled(e) {
        if (!(e.target instanceof Element)) {
            return;
        }
        if (e.target.classList.contains('mc-body')) {
            this.mark();
        } else if (e.target.classList.contains('mc-schedule')) {
            this.more();
        }
    }

    mark() {
        const body = this.root.querySelector('.mc-body');
        if (!this.closed && body) {
            markColumns(body);
        }
    }

    reveal(mark) {
        const body = mark.closest('.mc-body');
        const column = mark.parentElement;
        if (!body || !column) {
            return;
        }
        const view = viewOf(body);
        const up = mark.classList.contains('mc-mark-up');
        const span = nearestOutside(spansOf(column, view.offset), view.top, view.bottom, up);
        const top = span ? revealOf(span, body.clientHeight, up, mark.offsetHeight + SCROLL_MARGIN) : up ? 0 : body.scrollHeight;
        body.scrollTo({ top, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
    }

    more() {
        const list = this.root.querySelector('.mc-schedule[data-more]');
        if (this.closed || this.extending || !list || !needsMore(list.scrollHeight, list.scrollTop, list.clientHeight)) {
            return;
        }
        this.extending = true;
        limited(this.dotnet.invokeMethodAsync('OnScheduleEndAsync'), () => {
            this.extending = false;
        }).then(() => {
            this.extending = false;
            this.more();
        }, () => {
            this.extending = false;
        });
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
        const raw = this.firstMinute + ((y - column.rect.top) / (this.hourHeight / 60));
        return within(round(raw / this.slot) * this.slot, this.firstMinute, this.lastMinute);
    }

    topOf(column, minute) {
        return column.rect.top + ((within(minute, this.firstMinute, this.lastMinute) - this.firstMinute) * this.hourHeight / 60);
    }

    place(minute, length, from) {
        const kept = length > 0 ? length : this.slot;
        return this.hidesHours ? placeIn(minute, kept, this.firstMinute, this.lastMinute, from) : placeInDay(minute, kept, this.slot, from);
    }

    dateAt(x, y) {
        return (this.columnAt(x)?.element ?? this.cellAt(x, y))?.dataset.date ?? null;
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

    edgeOf(item, x, y, width) {
        if ((item.dataset.readOnly === 'true') || item.classList.contains('mc-chip')) {
            return null;
        }
        const rect = item.getBoundingClientRect();
        const border = item.clientTop;
        const timed = item.classList.contains('mc-event');
        const edge = timed ? edgeAt(y - rect.top - border, rect.height - (2 * border), width) : edgeAt(x - rect.left, rect.width, width);
        const [before, after] = timed ? ['mc-continues-up', 'mc-continues-down'] : ['mc-continues-left', 'mc-continues-right'];
        return (edge === null) || item.classList.contains(edge === 'start' ? before : after) ? null : edge;
    }

    kindOf(target, x, y, width) {
        if (!(target instanceof Element) || target.closest('button, .mc-mark')) {
            return null;
        }
        const item = this.itemOf(target);
        if (item) {
            const edge = this.edgeOf(item, x, y, width);
            return { kind: `${edge === null ? 'move' : 'resize'}-${item.classList.contains('mc-event') ? 'time' : 'day'}`, edge, item };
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
        const dragging = this.drag || this.external;
        const id = item.dataset.id;
        if ((e.key === 'Enter') || (e.key === ' ')) {
            e.preventDefault();
            if (!dragging) {
                this.dotnet.invokeMethodAsync('OnItemClickAsync', id, ...anchorOf(item.getBoundingClientRect()), item.dataset.resource ?? null).catch(() => { });
            }
            return;
        }
        if (!e.altKey) {
            return;
        }
        if (dragging || this.settling || (item.dataset.readOnly === 'true')) {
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
                call = this.dotnet.invokeMethodAsync('OnShiftAsync', id, 0, resource, focus);
            } else {
                call = this.dotnet.invokeMethodAsync('OnStepAsync', id, step);
            }
        } else if ((e.key === 'ArrowUp') || (e.key === 'ArrowDown')) {
            const step = e.key === 'ArrowUp' ? -1 : 1;
            if (item.classList.contains('mc-event')) {
                call = this.dotnet.invokeMethodAsync(e.shiftKey ? 'OnExtendAsync' : 'OnStepTimeAsync', id, item.closest('.mc-column').dataset.date, step);
            } else if (e.shiftKey && !item.classList.contains('mc-chip')) {
                call = this.dotnet.invokeMethodAsync('OnExtendDaysAsync', id, step);
            }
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
        if (this.drag || this.pending || (e.pointerType === 'touch') || (e.button !== 0)) {
            return;
        }
        const found = this.kindOf(e.target, e.clientX, e.clientY, MOUSE_EDGE);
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
            this.pointerUp(e, false);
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
            if (commit) {
                this.drag.x = e.clientX;
                this.drag.y = e.clientY;
                this.update();
            }
            this.suppressClick();
            this.finish(commit);
        } else if (pending.canceled) {
            this.suppressClick();
        } else if (commit) {
            this.click(pending);
        }
    }

    blurred() {
        if (!this.pending) {
            return;
        }
        if (this.pending.touch) {
            this.clearTouch();
        } else {
            this.removePointer();
            this.pending = null;
        }
        if (this.drag) {
            this.finish(false);
        }
    }

    touchStart(e) {
        if (this.drag || this.pending || (e.touches.length !== 1)) {
            return;
        }
        const touch = e.touches[0];
        const found = this.kindOf(e.target, touch.clientX, touch.clientY, TOUCH_EDGE);
        if (!found) {
            return;
        }
        const pending = { ...found, x: touch.clientX, y: touch.clientY, touchId: touch.identifier, touch: true, timer: 0, target: e.target };
        this.pending = pending;
        pending.timer = afterLongPress(() => {
            if ((this.pending === pending) && !this.drag) {
                this.begin();
            }
        });
        e.target.addEventListener('touchmove', this.onTouchMove, { passive: false });
        e.target.addEventListener('touchend', this.onTouchEnd, { passive: false });
        e.target.addEventListener('touchcancel', this.onTouchEnd, { passive: false });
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
            this.update();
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
        if (!this.pending?.touch) {
            return;
        }
        const { timer, target } = this.pending;
        this.pending = null;
        clearTimeout(timer);
        target.removeEventListener('touchmove', this.onTouchMove, { passive: false });
        target.removeEventListener('touchend', this.onTouchEnd, { passive: false });
        target.removeEventListener('touchcancel', this.onTouchEnd, { passive: false });
        document.removeEventListener('contextmenu', preventDefault, true);
    }

    begin() {
        const p = this.pending;
        if (this.settling || (p.item?.dataset.readOnly === 'true')) {
            if (!p.touch) {
                p.canceled = true;
            }
            return;
        }
        const d = { kind: p.kind, edge: p.edge, item: p.item, x: p.x, y: p.y, originX: p.x, originY: p.y, moved: !p.touch, ready: false, edgeY: null, threshold: p.touch ? TOUCH_THRESHOLD : MOUSE_THRESHOLD, result: null, from: p.item?.dataset.resource ?? null };
        if (p.item) {
            d.id = p.item.dataset.id;
            d.start = p.item.dataset.start ? parse(p.item.dataset.start) : null;
            d.end = p.item.dataset.end ? parse(p.item.dataset.end) : null;
            d.look = lookOf(p.item);
        }
        if (d.kind === 'move-time') {
            const at = this.timeAt(p.x, p.y, (v) => v);
            const base = at ? dayStart(at.column.element.dataset.date) : 0;
            d.grab = at ? at.minutes - base : 0;
            d.offset = at ? d.start - base : 0;
        } else if (d.kind === 'move-day') {
            d.grabDate = this.cellAt(p.x, p.y)?.dataset.date ?? null;
        } else if (d.kind === 'create-time') {
            d.anchor = this.timeAt(p.x, p.y, Math.floor);
        } else if (d.kind === 'create-day') {
            const cell = this.cellAt(p.x, p.y);
            d.anchorDate = cell?.dataset.date ?? null;
            d.anchorResource = cell?.dataset.resource ?? null;
        } else if (d.kind === 'resize-time') {
            d.column = this.columnAt(p.item.getBoundingClientRect().left + 1);
        } else if (d.kind === 'resize-day') {
            d.first = p.item.dataset.first;
            d.days = Number(p.item.dataset.days) || 1;
            d.limit = wholeDays(d.start === null ? d.days * 1440 : d.end - d.start) - 1;
        }
        this.takeTheme();
        this.drag = d;
        if (d.id) {
            this.dim(d.id, true);
        }
        document.body.style.userSelect = 'none';
        window.addEventListener('keydown', this.onWindowKeyDown, true);
        window.addEventListener('scroll', this.onWindowScroll, true);
        this.aimDrag(d);
        this.frame = requestAnimationFrame(() => this.tick());
        this.update();
    }

    takeTheme() {
        this.theme = themeOf(this.root, THEME_NAMES);
        for (const element of this.previews) {
            applyTheme(element, this.theme);
        }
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
        this.aimDrag(d);
        if (d.ready && d.moved && this.scrollEdge(d.x, d.y)) {
            this.update();
        }
        this.frame = requestAnimationFrame(() => this.tick());
    }

    aimDrag(d) {
        this.aim(d, (d.kind === 'create-time') || (d.kind === 'resize-time') || (((d.kind === 'move-time') || (d.kind === 'move-day')) && (this.zoneAt(d.x, d.y) === 'time')));
    }

    aim(state, scrolls) {
        const delta = scrolls ? this.edgeDelta(state.x, state.y) : null;
        if (!delta) {
            state.ready = delta === 0;
            state.edgeY = null;
        } else if (!state.ready) {
            if (state.edgeY === null) {
                state.edgeY = state.y;
            }
            state.ready = (delta < 0 ? state.edgeY - state.y : state.y - state.edgeY) >= state.threshold;
        }
    }

    edgeDelta(x, y) {
        const rect = this.root.querySelector('.mc-body')?.getBoundingClientRect();
        if (!rect || (x < rect.left) || (x > rect.right)) {
            return null;
        }
        return y < rect.top + EDGE_ZONE ? -EDGE_SPEED : y > rect.bottom - EDGE_ZONE ? EDGE_SPEED : 0;
    }

    scrollEdge(x, y) {
        const delta = this.edgeDelta(x, y);
        if (!delta) {
            return false;
        }
        const body = this.root.querySelector('.mc-body');
        const before = body.scrollTop;
        body.scrollTop += delta;
        return body.scrollTop !== before;
    }

    update() {
        const d = this.drag;
        const column = d.anchor?.column ?? d.column;
        const shown = column ? column.element.isConnected : this.root.querySelector(d.kind === 'move-time' ? '.mc-column' : '.mc-cell') !== null;
        if (!shown) {
            this.cancel();
            return;
        }
        const zone = this.zoneAt(d.x, d.y);
        if ((d.kind === 'create-time') && d.anchor) {
            d.anchor.column.rect = d.anchor.column.element.getBoundingClientRect();
            const minutes = this.minuteIn(d.anchor.column, d.y, Math.floor);
            const base = dayStart(d.anchor.column.element.dataset.date);
            const anchor = d.anchor.minutes - base;
            const start = Math.min(anchor, minutes);
            const end = Math.min(Math.max(anchor, minutes) + this.slot, this.lastMinute);
            d.result = { start: base + start, end: base + end, allDay: false, resource: d.anchor.column.element.dataset.resource ?? null };
            this.showTime(d.anchor.column, start, end, null);
        } else if ((d.kind === 'create-day') && d.anchorDate) {
            const date = this.dateAt(d.x, d.y) ?? d.date ?? d.anchorDate;
            d.date = date;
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
            const length = d.end - d.start;
            const start = this.place(moveBySlots(d.offset, at.minutes - base - d.grab, this.slot), length, d.offset);
            d.result = { start: base + start, end: base + start + length, allDay: false, resource: at.column.element.dataset.resource ?? null };
            this.showTime(at.column, start, start + length, d.look);
        } else if (d.kind === 'move-day') {
            if (zone === 'time') {
                const at = this.timeAt(d.x, d.y, Math.floor);
                if (at) {
                    const length = d.start === null ? this.defaultMinutes : d.end - d.start;
                    const base = dayStart(at.column.element.dataset.date);
                    const start = this.place(at.minutes - base, length);
                    d.result = { start: base + start, end: base + start + length, allDay: false, convert: true, resource: at.column.element.dataset.resource ?? null };
                    this.showTime(at.column, start, start + length, d.look);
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
        } else if (d.kind === 'resize-day') {
            const date = this.dateAt(d.x, d.y);
            if (date) {
                const starts = d.edge === 'start';
                const shift = starts ? Math.min(dayDiff(d.first, date), d.limit) : Math.max(dayDiff(d.first, date) + 1 - d.days, -d.limit);
                d.result = { shift };
                this.showDays(starts ? addDays(d.first, shift) : d.first, addDays(d.first, starts ? d.days : d.days + shift), d.from);
            }
        } else if ((d.kind === 'resize-time') && d.column) {
            d.column.rect = d.column.element.getBoundingClientRect();
            const base = dayStart(d.column.element.dataset.date);
            const first = base + this.firstMinute;
            const last = base + this.lastMinute;
            const [start, end] = d.edge === 'start'
                ? [Math.max(Math.min(base + this.minuteIn(d.column, d.y, Math.floor), (this.hidesHours ? Math.min(d.end, last) : d.end) - this.slot), first), d.end]
                : [d.start, Math.min(Math.max(base + this.minuteIn(d.column, d.y, Math.ceil), (this.hidesHours ? Math.max(d.start, first) : d.start) + this.slot), last)];
            d.result = { start, end, allDay: false };
            this.showTime(d.column, start - base, end - base, d.look);
        }
    }

    preview(index, look) {
        while (this.previews.length <= index) {
            const element = document.createElement('div');
            element.className = 'mc-preview';
            element.setAttribute('aria-hidden', 'true');
            if (this.theme) {
                applyTheme(element, this.theme);
            }
            putOnTop(element);
            this.previews.push(element);
        }
        const element = this.previews[index];
        const style = look?.style;
        element.classList.toggle('mc-preview-range', !look);
        element.classList.toggle('mc-preview-item', !!look && !style);
        element.style.setProperty('--mc-color', look?.color ?? '');
        element.style.backgroundColor = style?.backgroundColor ?? '';
        element.style.backgroundImage = style?.backgroundImage ?? '';
        element.style.color = style?.color ?? '';
        element.style.textDecorationLine = style?.textDecorationLine ?? '';
        element.style.setProperty('--mc-preview-edge', style?.outline ?? '');
        element.textContent = look?.title ?? '';
        return element;
    }

    hidePreviews(from) {
        for (const element of this.previews.splice(from)) {
            element.remove();
        }
    }

    showTime(column, start, end, look) {
        const body = this.root.querySelector('.mc-body').getBoundingClientRect();
        const top = Math.max(this.topOf(column, start), body.top);
        const bottom = Math.min(this.topOf(column, end), body.bottom);
        const element = this.preview(0, look);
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
        const lane = this.root.querySelector('.mc-allday')?.getBoundingClientRect();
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
                rows.set(key, { left: rect.left, right: rect.right, top: Math.max(rect.top, lane?.top ?? rect.top), bottom: Math.min(rect.bottom, lane?.bottom ?? rect.bottom) });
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

    cancel() {
        if (this.pending) {
            this.pending.canceled = true;
        }
        this.finish(false);
    }

    finish(commit) {
        const d = this.drag;
        this.drag = null;
        cancelAnimationFrame(this.frame);
        window.removeEventListener('keydown', this.onWindowKeyDown, true);
        window.removeEventListener('scroll', this.onWindowScroll, true);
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
                    call = this.dotnet.invokeMethodAsync('OnShiftAsync', d.id, r.shift, d.from, r.resource ?? null);
                }
            } else if (d.kind === 'resize-day') {
                if (r.shift) {
                    call = this.dotnet.invokeMethodAsync('OnResizeDaysAsync', d.id, d.edge === 'start', r.shift);
                }
            } else if (d.kind === 'resize-time') {
                if ((r.start !== d.start) || (r.end !== d.end)) {
                    call = this.dotnet.invokeMethodAsync('OnResizeAsync', d.id, r.start === d.start ? null : format(r.start), r.end === d.end ? null : format(r.end));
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

    enterExternal(carry) {
        this.external = { carry, x: 0, y: 0, result: null, ready: false, edgeY: null, threshold: carry.touch ? TOUCH_THRESHOLD : MOUSE_THRESHOLD };
        this.takeTheme();
        this.externalFrame = requestAnimationFrame(() => this.externalTick());
    }

    moveExternal(x, y) {
        const e = this.external;
        e.x = x;
        e.y = y;
        this.updateExternal();
        return e.result !== null;
    }

    externalTick() {
        const e = this.external;
        if (!e) {
            return;
        }
        this.aim(e, this.zoneAt(e.x, e.y) === 'time');
        if (e.ready && this.scrollEdge(e.x, e.y)) {
            this.updateExternal();
        }
        this.externalFrame = requestAnimationFrame(() => this.externalTick());
    }

    updateExternal() {
        const e = this.external;
        const minutes = e.carry.minutes ?? this.defaultMinutes;
        const zone = this.zoneAt(e.x, e.y);
        e.result = null;
        if (zone === 'time') {
            const at = this.timeAt(e.x, e.y, Math.floor);
            if (at) {
                const base = dayStart(at.column.element.dataset.date);
                const start = this.place(at.minutes - base, minutes);
                e.result = { start: base + start, allDay: false, resource: at.column.element.dataset.resource ?? null };
                this.showTime(at.column, start, start + minutes, e.carry.look);
            }
        } else if (zone !== null) {
            const cell = this.cellAt(e.x, e.y);
            const date = cell?.dataset.date;
            if (date) {
                const resource = cell.dataset.resource ?? null;
                e.result = { start: dayStart(date), allDay: true, resource };
                this.showDays(date, addDays(date, wholeDays(minutes)), resource);
            }
        }
        if (!e.result) {
            this.hidePreviews(0);
        }
    }

    leaveExternal() {
        cancelAnimationFrame(this.externalFrame);
        this.external = null;
        this.hidePreviews(0);
    }

    dropExternal() {
        cancelAnimationFrame(this.externalFrame);
        const e = this.external;
        this.external = null;
        const r = e?.result;
        if (!r) {
            this.hidePreviews(0);
            return false;
        }
        const rect = this.previews[0]?.getBoundingClientRect() ?? new DOMRect(e.x, e.y, 0, 0);
        this.settle(this.dotnet.invokeMethodAsync('OnDropAsync', e.carry.value, e.carry.duration, format(r.start), r.allDay, ...anchorOf(rect), r.resource), null);
        return true;
    }

    settle(call, focusId, focusResource = null) {
        const state = { done: false, observer: null };
        const from = document.activeElement;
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
            const active = document.activeElement;
            if (focusId && ((active === document.body) || ((active === from) && (from.dataset.id !== focusId)))) {
                const selector = `[data-id="${CSS.escape(focusId)}"]`;
                const element = ((focusResource !== null) && this.root.querySelector(`${selector}[data-resource="${CSS.escape(focusResource)}"]`)) || this.root.querySelector(selector);
                element?.focus({ preventScroll: true });
            }
        };
        state.observer = new MutationObserver((records) => {
            if (changesAnItem(records)) {
                end();
            }
        });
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
                const base = dayStart(at.column.element.dataset.date);
                const start = at.minutes - base;
                const end = this.hidesHours ? Math.min(start + this.defaultMinutes, this.lastMinute) : start + this.defaultMinutes;
                this.dotnet.invokeMethodAsync('OnSelectAsync', format(base + start), format(base + end), false, at.column.rect.left, this.topOf(at.column, start), at.column.rect.width, (end - start) * this.hourHeight / 60, at.column.element.dataset.resource ?? null).catch(() => { });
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
        const mark = e.target instanceof Element ? e.target.closest('.mc-mark[data-count]') : null;
        if (mark && this.root.contains(mark)) {
            e.preventDefault();
            this.reveal(mark);
            return;
        }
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
        calendars.delete(this.root);
        this.closed = true;
        cancelAnimationFrame(this.watching);
        if (this.drag) {
            this.finish(false);
        }
        if (this.external) {
            const carry = this.external.carry;
            this.leaveExternal();
            carry.source.lost(this);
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
        this.root.removeEventListener('pointerenter', markPen);
        this.root.removeEventListener('pointerleave', markPen);
        this.root.removeEventListener('scroll', this.onScroll, true);
        window.removeEventListener('blur', this.onBlur);
        this.resizeObserver.disconnect();
        this.observer.disconnect();
        this.hidePreviews(0);
        this.root.removeAttribute('data-pen');
        delete this.root.dataset.attached;
    }
}

class DragSource {
    constructor(element) {
        this.element = element;
        this.carry = null;
        this.stop = null;
        this.armed = false;
        this.onDown = (e) => this.down(e);
        this.onTouchMove = (e) => {
            if (this.armed) {
                e.preventDefault();
            }
        };
        element.addEventListener('pointerdown', this.onDown);
        element.addEventListener('touchmove', this.onTouchMove, { passive: false });
        element.addEventListener('pointerenter', markPen);
        element.addEventListener('pointerleave', markPen);
        element.dataset.attached = '';
    }

    down(event) {
        if (event.button !== 0) {
            return;
        }
        const touch = event.pointerType === 'touch';
        if (!touch) {
            event.preventDefault();
        }
        const start = { x: event.clientX, y: event.clientY };
        let dragging = false;
        let armed = !touch;
        this.armed = armed;
        const timer = touch
            ? afterLongPress(() => {
                if (this.stop === end) {
                    armed = true;
                    this.armed = true;
                    this.element.setAttribute('data-armed', '');
                }
            })
            : 0;
        const block = (e) => e.preventDefault();
        const move = (e) => {
            if (e.pointerId !== event.pointerId) {
                return;
            }
            if ((e.buttons & 1) === 0) {
                cancel();
                return;
            }
            if (!dragging) {
                const distance = Math.hypot(e.clientX - start.x, e.clientY - start.y);
                if (!armed) {
                    if (distance >= TOUCH_THRESHOLD) {
                        end();
                    }
                    return;
                }
                if (distance < (touch ? TOUCH_THRESHOLD : MOUSE_THRESHOLD)) {
                    return;
                }
                dragging = true;
                this.lift(touch);
            }
            this.move(e.clientX, e.clientY);
        };
        const up = (e) => {
            if (e.pointerId !== event.pointerId) {
                return;
            }
            if (dragging) {
                this.drop(e.clientX, e.clientY);
            }
            end();
        };
        const cancel = (e) => {
            if (e && (e.pointerId !== undefined) && (e.pointerId !== event.pointerId)) {
                return;
            }
            if (dragging) {
                this.cancel(true);
            }
            end();
        };
        const key = (e) => {
            if (e.key === 'Escape') {
                e.preventDefault();
                cancel();
            }
        };
        const second = (e) => {
            if ((e.pointerType === 'touch') && (e.pointerId !== event.pointerId)) {
                cancel();
            }
        };
        const scroll = () => {
            if (dragging) {
                this.move(this.carry.x, this.carry.y);
            }
        };
        const end = () => {
            clearTimeout(timer);
            this.armed = false;
            this.element.removeAttribute('data-armed');
            if (this.stop === end) {
                this.stop = null;
            }
            window.removeEventListener('pointerdown', second, true);
            window.removeEventListener('pointermove', move);
            window.removeEventListener('pointerup', up);
            window.removeEventListener('pointercancel', cancel);
            window.removeEventListener('blur', cancel);
            window.removeEventListener('keydown', key, true);
            window.removeEventListener('scroll', scroll, true);
            window.removeEventListener('contextmenu', block, true);
        };
        this.stop = end;
        window.addEventListener('pointerdown', second, true);
        window.addEventListener('pointermove', move);
        window.addEventListener('pointerup', up);
        window.addEventListener('pointercancel', cancel);
        window.addEventListener('blur', cancel);
        window.addEventListener('keydown', key, true);
        window.addEventListener('scroll', scroll, true);
        if (touch) {
            window.addEventListener('contextmenu', block, true);
        }
    }

    lift(touch) {
        const data = this.element.dataset;
        const look = data.musselTitle ? { title: data.musselTitle, color: data.musselColor ?? null } : null;
        this.carry = { source: this, view: null, value: data.musselValue ?? null, duration: data.musselDuration ?? null, minutes: minutesOf(data.musselDuration), look, ghost: look ? this.ghost(look) : null, touch, x: 0, y: 0 };
    }

    ghost(look) {
        const ghost = document.createElement('div');
        ghost.className = 'mussel-calendar-drag-ghost';
        ghost.setAttribute('aria-hidden', 'true');
        ghost.textContent = look.title;
        applyTheme(ghost, themeOf(this.element, GHOST_NAMES));
        ghost.style.setProperty('--mc-color', look.color ?? '');
        putOnTop(ghost);
        return ghost;
    }

    move(x, y) {
        const c = this.carry;
        c.x = x;
        c.y = y;
        const view = viewAt(x, y);
        if (view !== c.view) {
            c.view?.leaveExternal();
            c.view = view;
            view?.enterExternal(c);
        }
        const placed = c.view?.moveExternal(x, y) ?? false;
        if (c.ghost) {
            c.ghost.style.left = `${x}px`;
            c.ghost.style.top = `${y}px`;
            c.ghost.hidden = placed;
        }
    }

    drop(x, y) {
        this.move(x, y);
        const c = this.carry;
        this.carry = null;
        const placed = c.view?.dropExternal() ?? false;
        if (c.ghost) {
            if (placed) {
                c.ghost.remove();
            } else {
                returnGhost(c.ghost, this.element, c);
            }
        }
    }

    cancel(back) {
        const c = this.carry;
        if (!c) {
            return;
        }
        this.carry = null;
        c.view?.leaveExternal();
        if (c.ghost) {
            if (back) {
                returnGhost(c.ghost, this.element, c);
            } else {
                c.ghost.remove();
            }
        }
    }

    lost(view) {
        if (this.carry?.view === view) {
            this.carry.view = null;
            if (this.carry.ghost) {
                this.carry.ghost.hidden = false;
            }
        }
    }

    dispose() {
        this.cancel(false);
        this.stop?.();
        this.element.removeEventListener('pointerdown', this.onDown);
        this.element.removeEventListener('touchmove', this.onTouchMove, { passive: false });
        this.element.removeEventListener('pointerenter', markPen);
        this.element.removeEventListener('pointerleave', markPen);
        this.element.removeAttribute('data-pen');
        delete this.element.dataset.attached;
    }
}

class MiniMonth {
    constructor(root, dotnet) {
        this.root = root;
        this.dotnet = dotnet;
        this.target = null;
        this.onKeyDown = (e) => this.keyDown(e);
        this.onClick = () => {
            this.target = null;
        };
        this.onFocusOut = (e) => {
            if (!root.contains(e.relatedTarget)) {
                this.target = null;
            }
        };
        root.addEventListener('keydown', this.onKeyDown);
        root.addEventListener('click', this.onClick);
        root.addEventListener('focusout', this.onFocusOut);
    }

    keyDown(e) {
        const cell = e.target instanceof Element ? e.target.closest('td[data-date]') : null;
        if (!cell || !this.root.contains(cell) || e.altKey || e.ctrlKey || e.metaKey) {
            return;
        }
        const from = this.target?.date ?? cell.dataset.date;
        if ((e.key === 'Enter') || (e.key === ' ')) {
            e.preventDefault();
            this.dotnet.invokeMethodAsync('OnSelectDateAsync', from).catch(() => { });
            return;
        }
        const date = targetOf(cell, e, from);
        if (!date) {
            if (isMoveKey(e.key)) {
                e.preventDefault();
            }
            return;
        }
        e.preventDefault();
        const target = { date };
        this.target = target;
        this.focus();
        const answered = () => {
            if (this.target) {
                this.focus();
            }
            if (this.target === target) {
                this.target = null;
            }
        };
        this.dotnet.invokeMethodAsync('OnFocusDateAsync', date).then(answered, answered);
    }

    focus() {
        if (this.root.contains(document.activeElement)) {
            this.root.querySelector(this.target ? `td[data-date="${this.target.date}"]:not(.mm-outside)` : 'td[tabindex="0"]')?.focus();
        }
    }

    dispose() {
        this.root.removeEventListener('keydown', this.onKeyDown);
        this.root.removeEventListener('click', this.onClick);
        this.root.removeEventListener('focusout', this.onFocusOut);
        delete this.root.dataset.attached;
    }
}

export function attach(root, dotnet) {
    const calendar = new Calendar(root, dotnet);
    return {
        fit: () => calendar.fit(),
        ready: () => {
            root.dataset.attached = '';
            return zoneOf();
        },
        dispose: () => calendar.dispose()
    };
}

export function attachSource(element) {
    const source = new DragSource(element);
    return {
        dispose: () => source.dispose()
    };
}

export function attachMiniMonth(root, dotnet) {
    const miniMonth = new MiniMonth(root, dotnet);
    return {
        focus: () => miniMonth.focus(),
        ready: () => {
            root.dataset.attached = '';
            return zoneOf();
        },
        dispose: () => miniMonth.dispose()
    };
}
