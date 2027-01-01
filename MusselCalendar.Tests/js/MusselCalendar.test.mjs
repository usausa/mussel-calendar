import { test } from 'node:test';
import assert from 'node:assert/strict';
import { addDays, addMonths, attachMiniMonth, changesAnItem, edgeAt, format, isMoveKey, minutesOf, moveBySlots, nearestOutside, needsMore, neighborResource, outsideOf, placeIn, placeInDay, revealOf, targetOf, wholeDays } from '../../MusselCalendar/wwwroot/MusselCalendar.js';

const key = (date, name, cellIndex = 0, shiftKey = false) => targetOf({ dataset: { date }, cellIndex }, { key: name, shiftKey });

test('dates before the year 1000 keep four digits', () => {
    assert.equal(addDays('0001-01-01', 1), '0001-01-02');
    assert.equal(addDays('0999-12-31', 1), '1000-01-01');
    assert.equal(addMonths('0050-01-31', 1), '0050-02-28');
    assert.equal(addMonths('0001-03-15', -1), '0001-02-15');
    assert.equal(format(Date.parse('0005-06-07T08:09:00Z') / 60000), '0005-06-07T08:09:00');
});

test('a time keeps its seconds', () => {
    for (const time of ['2026-11-12T05:07:20', '2026-11-12T05:07:59', '0001-01-01T00:00:01', '9999-12-31T23:59:59']) {
        assert.equal(format(Date.parse(`${time}Z`) / 60000), time);
    }
});

test('keys stop at the first and the last day', () => {
    assert.equal(key('0001-01-01', 'ArrowLeft'), null);
    assert.equal(key('0001-01-15', 'PageUp'), null);
    assert.equal(key('9999-12-31', 'ArrowRight'), null);
    assert.equal(key('9999-12-15', 'PageDown', 0, true), null);
    assert.equal(key('0001-02-15', 'PageUp'), '0001-01-15');
    assert.equal(key('0001-01-02', 'Home', 1), '0001-01-01');
});

test('home and end reach the first and the last day of the calendar', () => {
    assert.equal(key('0001-01-03', 'Home', 3), '0001-01-01');
    assert.equal(key('9999-12-29', 'End', 3), '9999-12-31');
    assert.equal(key('2026-11-18', 'Home', 3), '2026-11-15');
});

test('home and end skip the week number at the start of a row', () => {
    const numbered = (date, name, cellIndex) => targetOf({ dataset: { date }, cellIndex, parentElement: { querySelector: () => ({}) } }, { key: name, shiftKey: false });
    assert.equal(numbered('2026-11-18', 'Home', 4), '2026-11-15');
    assert.equal(numbered('2026-11-18', 'End', 4), '2026-11-21');
});

test('home and end follow a day the cell does not show yet', () => {
    const cell = { dataset: { date: '2026-12-31' }, cellIndex: 4 };
    const from = (date, name) => targetOf(cell, { key: name, shiftKey: false }, date);
    assert.equal(from('2027-01-02', 'Home'), '2026-12-27');
    assert.equal(from('2027-01-03', 'Home'), '2027-01-03');
    assert.equal(from('2027-01-05', 'End'), '2027-01-09');
    assert.equal(from('2026-12-20', 'End'), '2026-12-26');
    assert.equal(from('2027-01-05', 'ArrowRight'), '2027-01-06');
});

test('resource keys stop at the first and the last resource', () => {
    const ids = ['a', 'b', 'c'];
    assert.equal(neighborResource(ids, 'b', -1), 'a');
    assert.equal(neighborResource(ids, 'b', 1), 'c');
    assert.equal(neighborResource(ids, 'a', -1), null);
    assert.equal(neighborResource(ids, 'c', 1), null);
    assert.equal(neighborResource(ids, 'x', 1), null);
});

test('move keys are the arrows, home, end and the page keys', () => {
    for (const name of ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End', 'PageUp', 'PageDown']) {
        assert.equal(isMoveKey(name), true, name);
    }
    assert.equal(isMoveKey('a'), false);
    assert.equal(isMoveKey('Enter'), false);
});

test('the length of a drag source is read from its ticks', () => {
    assert.equal(minutesOf('18000000000'), 30);
    assert.equal(minutesOf('54000000000'), 90);
    assert.equal(minutesOf('900000000'), 1.5);
    assert.equal(minutesOf('0'), null);
    assert.equal(minutesOf('-600000000'), null);
    assert.equal(minutesOf('1e9'), null);
    assert.equal(minutesOf(''), null);
    assert.equal(minutesOf(undefined), null);
});

test('a length on days rounds up to whole days', () => {
    assert.equal(wholeDays(30), 1);
    assert.equal(wholeDays(1440), 1);
    assert.equal(wholeDays(1441), 2);
    assert.equal(wholeDays(2160), 2);
    assert.equal(wholeDays(2880), 2);
});

test('an item placed in the hours keeps its length and ends within them', () => {
    assert.equal(placeIn(600, 60, 480, 1080), 600);
    assert.equal(placeIn(1065, 60, 480, 1080), 1020);
    assert.equal(placeIn(420, 60, 480, 1080), 480);
    assert.equal(placeIn(600, 700, 480, 1080), 480);
});

test('a move adds whole slots to the time of an item', () => {
    assert.deepEqual([0, 7, 8, 15, -7, -8, 60].map((distance) => moveBySlots(550, distance, 15)), [550, 550, 565, 565, 550, 535, 610]);
    assert.equal(moveBySlots(-120, 30, 30), -90);
});

test('an item placed in a day keeps a slot on it', () => {
    assert.deepEqual([-60, -45, 0, 1425, 1440].map((minute) => placeInDay(minute, 60, 15)), [-45, -45, 0, 1425, 1425]);
    assert.deepEqual([-30, 0, 1440].map((minute) => placeInDay(minute, 15, 30)), [0, 0, 1410]);
    assert.deepEqual([1400, 1440].map((minute) => placeInDay(minute, 60, 50)), [1400, 1400]);
    assert.deepEqual([-30, 0, 30].map((minute) => placeInDay(minute, 15, 30, 540)), [0, 0, 30]);
    assert.equal(placeInDay(1440, 60, 2880), 0);
});

test('an item with less than a slot on a day stays there when it is moved to the side', () => {
    assert.deepEqual([1430, 1445].map((minute) => placeInDay(minute, 60, 15, 1430)), [1430, 1430]);
    assert.deepEqual([-235, -250].map((minute) => placeInDay(minute, 240, 15, -235)), [-235, -235]);
});

test('an item that already goes out of the hours goes no further out', () => {
    assert.deepEqual([240, 300, 780, 800].map((minute) => placeIn(minute, 300, 480, 1080, 300)), [300, 300, 780, 780]);
    assert.deepEqual([420, 480, 1020, 1050].map((minute) => placeIn(minute, 180, 480, 1080, 1020)), [480, 480, 1020, 1020]);
    assert.deepEqual([200, 300, 330].map((minute) => placeIn(minute, 900, 480, 1080, 300)), [300, 300, 300]);
    assert.deepEqual([-180, -120, 900, 1000].map((minute) => placeIn(minute, 240, 0, 1080, -120)), [-120, -120, 840, 840]);
});

test('the edges of an item take a third of it at most', () => {
    const at = (length, width, ...offsets) => offsets.map((offset) => edgeAt(offset, length, width));
    assert.deepEqual(at(48, 6, -1, 0, 5.9, 6, 41.9, 42, 48, 49), ['start', 'start', 'start', null, null, 'end', 'end', 'end']);
    assert.deepEqual(at(48, 12, 11.9, 12, 35.9, 36), ['start', null, null, 'end']);
    assert.deepEqual(at(12, 6, 3.9, 4, 7.9, 8), ['start', null, null, 'end']);
    assert.deepEqual(at(12, 12, 3.9, 4, 7.9, 8), ['start', null, null, 'end']);
});

test('only changes of items end the wait for an answer', () => {
    const element = ({ item = false, inItem = item, holdsItem = false } = {}) => ({ matches: () => item, closest: () => (inItem ? {} : null), querySelector: () => (holdsItem ? {} : null) });
    const column = element({ holdsItem: true });
    const line = element();
    const date = element();
    const item = element({ item: true });
    const title = element({ inItem: true });
    const text = {};
    assert.equal(changesAnItem([{ type: 'attributes', target: line }]), false);
    assert.equal(changesAnItem([{ type: 'childList', target: column, addedNodes: [], removedNodes: [line] }, { type: 'childList', target: column, addedNodes: [line], removedNodes: [] }]), false);
    assert.equal(changesAnItem([{ type: 'childList', target: column, addedNodes: [], removedNodes: [line] }, { type: 'childList', target: column, addedNodes: [line], removedNodes: [] }, { type: 'attributes', target: date }]), false);
    assert.equal(changesAnItem([{ type: 'childList', target: date, addedNodes: [text], removedNodes: [text] }]), false);
    assert.equal(changesAnItem([{ type: 'attributes', target: line }, { type: 'attributes', target: item }]), true);
    assert.equal(changesAnItem([{ type: 'attributes', target: date }, { type: 'attributes', target: title }]), true);
    assert.equal(changesAnItem([{ type: 'childList', target: column, addedNodes: [item], removedNodes: [] }]), true);
    assert.equal(changesAnItem([{ type: 'childList', target: element(), addedNodes: [], removedNodes: [column] }]), true);
    assert.equal(changesAnItem([{ type: 'childList', target: item, addedNodes: [text], removedNodes: [] }]), true);
});

test('only items wholly outside the view are counted above or below it', () => {
    const spans = [[0, 96], [300, 376], [370, 420], [500, 560], [857, 900], [912, 984], [1056, 1152]];
    assert.deepEqual(outsideOf(spans, 376, 857), [2, 3]);
    assert.deepEqual(outsideOf(spans, 0, 1152), [0, 0]);
    assert.deepEqual(outsideOf([], 376, 857), [0, 0]);
});

test('the nearest hidden item is the one closest to the edge of the view', () => {
    const spans = [[0, 96], [432, 446], [480, 528], [912, 984], [1056, 1152]];
    assert.deepEqual(nearestOutside(spans, 529, 1010, true), [480, 528]);
    assert.deepEqual(nearestOutside(spans, 529, 1010, false), [1056, 1152]);
    assert.deepEqual(nearestOutside(spans, 376, 857, false), [912, 984]);
    assert.equal(nearestOutside(spans, 0, 1152, true), null);
    assert.equal(nearestOutside(spans, 0, 1152, false), null);
});

test('of hidden items ending or starting together the longer one is the nearest', () => {
    assert.deepEqual(nearestOutside([[100, 200], [50, 200]], 300, 800, true), [50, 200]);
    assert.deepEqual(nearestOutside([[900, 950], [900, 1000]], 300, 800, false), [900, 1000]);
});

test('an item comes into view with a margin and never past the top', () => {
    assert.equal(revealOf([480, 528], 481, true, 26), 454);
    assert.equal(revealOf([912, 984], 481, false, 26), 529);
    assert.equal(revealOf([600, 1200], 481, false, 26), 574);
    assert.equal(revealOf([10, 50], 481, true, 26), 0);
});

test('the schedule asks for more days when less than a view is left below', () => {
    assert.equal(needsMore(1349, 0, 597), false);
    assert.equal(needsMore(1349, 200, 597), true);
    assert.equal(needsMore(500, 0, 597), true);
    assert.equal(needsMore(0, 0, 0), false);
});

test('a small month moves the focus only while it has it', () => {
    const inside = {};
    let moved = 0;
    const root = { dataset: {}, addEventListener: () => { }, contains: (node) => node === inside, querySelector: () => ({ focus: () => { moved++; } }) };
    const month = attachMiniMonth(root, {});
    try {
        globalThis.document = { activeElement: {} };
        month.focus();
        assert.equal(moved, 0);
        globalThis.document = { activeElement: inside };
        month.focus();
        assert.equal(moved, 1);
    } finally {
        delete globalThis.document;
    }
});

const smallMonth = (shown) => {
    const handlers = {};
    const calls = [];
    const cells = new Map();
    const show = (...dates) => {
        cells.clear();
        dates.forEach((date) => cells.set(date, { date }));
    };
    show(...shown);
    const root = {
        dataset: {},
        addEventListener: (name, handler) => { handlers[name] = handler; },
        removeEventListener: (name) => { delete handlers[name]; },
        contains: (node) => (node !== null) && (node instanceof Element),
        querySelector: (selector) => {
            const date = /data-date="([^"]+)"/.exec(selector)?.[1];
            return date === undefined ? { focus: () => { focused.push('tabindex'); } } : cells.has(date) ? { focus: () => { focused.push(date); } } : null;
        }
    };
    const focused = [];
    class Element {
        constructor(date) {
            this.dataset = { date };
            this.cellIndex = 4;
        }

        closest() {
            return this;
        }
    }
    globalThis.Element = Element;
    const cell = new Element(shown[0]);
    globalThis.document = { activeElement: cell };
    const month = attachMiniMonth(root, { invokeMethodAsync: (name, date) => new Promise((resolve, reject) => { calls.push({ name, date, resolve, reject }); }) });
    const press = (key) => handlers.keydown({ target: cell, key, preventDefault: () => { } });
    return { calls, cell, focused, handlers, month, press, show };
};
const answered = () => new Promise((resolve) => { setTimeout(resolve, 0); });

test('a refused month takes the keys back to the shown day', async () => {
    const { calls, press, focused } = smallMonth(['2026-12-31']);
    press('ArrowRight');
    press('Enter');
    assert.deepEqual(calls.map((call) => call.date), ['2027-01-01', '2027-01-01']);
    calls[0].resolve();
    await answered();
    press('Enter');
    assert.equal(calls[2].date, '2026-12-31');
    assert.deepEqual(focused, []);
});

test('the keys go on from the day of the last key until its answer', async () => {
    const { calls, press, focused, month, show } = smallMonth(['2026-12-31']);
    press('ArrowRight');
    press('ArrowRight');
    show('2027-01-01', '2027-01-02');
    calls[0].resolve();
    await answered();
    assert.deepEqual(focused, ['2027-01-02']);
    month.focus();
    assert.deepEqual(focused, ['2027-01-02', '2027-01-02']);
    press('ArrowRight');
    assert.equal(calls[2].date, '2027-01-03');
    calls[1].resolve();
    calls[2].reject(new Error('lost'));
    await answered();
    month.focus();
    assert.equal(focused.at(-1), 'tabindex');
});

test('a click or a focus that leaves the small month forgets the day of the last key', () => {
    const { calls, cell, handlers, press, month } = smallMonth(['2026-12-31']);
    press('ArrowRight');
    handlers.focusout({ relatedTarget: cell });
    press('Enter');
    handlers.focusout({ relatedTarget: null });
    press('Enter');
    press('ArrowRight');
    handlers.click();
    press('Enter');
    assert.deepEqual(calls.map((call) => call.date), ['2027-01-01', '2027-01-01', '2026-12-31', '2027-01-01', '2026-12-31']);
    month.dispose();
    assert.deepEqual(Object.keys(handlers), []);
});

test('the scripts tell the zone of the browser once they are ready', () => {
    const { month } = smallMonth(['2026-12-31']);
    const { id, offset } = month.ready();
    assert.equal(id, Intl.DateTimeFormat().resolvedOptions().timeZone);
    assert.equal(offset + new Date().getTimezoneOffset(), 0);
});
