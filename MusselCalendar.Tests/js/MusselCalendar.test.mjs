import { test } from 'node:test';
import assert from 'node:assert/strict';
import { addDays, addMonths, format, isMoveKey, neighborResource, targetOf } from '../../MusselCalendar/wwwroot/MusselCalendar.js';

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
