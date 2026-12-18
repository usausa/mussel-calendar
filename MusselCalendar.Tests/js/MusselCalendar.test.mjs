import { test } from 'node:test';
import assert from 'node:assert/strict';
import { addDays, addMonths, attachMiniMonth, changesAnItem, dropDays, format, isMoveKey, minutesOf, nearestOutside, needsMore, neighborResource, outsideOf, revealOf, targetOf } from '../../MusselCalendar/wwwroot/MusselCalendar.js';

const key = (date, name, cellIndex = 0, shiftKey = false) => targetOf({ dataset: { date }, cellIndex }, { key: name, shiftKey });

test('dates before the year 1000 keep four digits', () => {
    assert.equal(addDays('0001-01-01', 1), '0001-01-02');
    assert.equal(addDays('0999-12-31', 1), '1000-01-01');
    assert.equal(addMonths('0050-01-31', 1), '0050-02-28');
    assert.equal(addMonths('0001-03-15', -1), '0001-02-15');
    assert.equal(format(Date.parse('0005-06-07T08:09:00Z') / 60000), '0005-06-07T08:09:00');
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

test('a drop on days rounds the length up to whole days', () => {
    assert.equal(dropDays(30), 1);
    assert.equal(dropDays(1440), 1);
    assert.equal(dropDays(1441), 2);
    assert.equal(dropDays(2160), 2);
    assert.equal(dropDays(2880), 2);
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
