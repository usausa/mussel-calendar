import { test } from 'node:test';
import assert from 'node:assert/strict';
import { canDrawAt, contentText, cornerAngle, escapeXml, fitRadii, gradientSegments, num, pageOrientation, parseColor, parseGradient, parseShadows, printStyle, resolveStops, roundedPath, splitTop } from '../../MusselCalendar/wwwroot/MusselCalendarExport.js';

const BACKSLASH = String.fromCharCode(92);
const ELLIPSIS = String.fromCharCode(0x2026);
const px = (value) => ({ value, percent: false });
const near = (actual, expected, message) => assert.ok(Math.abs(actual - expected) < 1e-6, `${message ?? ''} ${actual} is not ${expected}`);

test('numbers keep two decimals and never write a negative zero', () => {
    assert.equal(num(1.234), '1.23');
    assert.equal(num(-1.236), '-1.24');
    assert.equal(num(2.5), '2.5');
    assert.equal(num(100), '100');
    assert.equal(num(-0.004), '0');
});

test('xml text escapes the markup characters and drops the characters xml cannot hold', () => {
    const tab = String.fromCharCode(9);
    const face = String.fromCodePoint(0x1F600);
    assert.equal(escapeXml('a<b>&"c"'), 'a&lt;b&gt;&amp;&quot;c&quot;');
    assert.equal(escapeXml(`x${String.fromCharCode(1)}y${tab}z`), `xy${tab}z`);
    assert.equal(escapeXml(`a${String.fromCharCode(0xD800)}b${String.fromCharCode(0xFFFE)}c`), 'abc');
    assert.equal(escapeXml(face), face);
    assert.equal(escapeXml(12), '12');
});

test('colors are read from hex from rgb in either syntax and from srgb', () => {
    assert.deepEqual(parseColor('#ABC'), { r: 170, g: 187, b: 204, a: 1 });
    assert.deepEqual(parseColor('#11223380'), { r: 17, g: 34, b: 51, a: 128 / 255 });
    assert.deepEqual(parseColor('rgb(1, 2, 3)'), { r: 1, g: 2, b: 3, a: 1 });
    assert.deepEqual(parseColor('rgba(10, 20, 30, 0.5)'), { r: 10, g: 20, b: 30, a: 0.5 });
    assert.deepEqual(parseColor('rgb(10 20 30 / 25%)'), { r: 10, g: 20, b: 30, a: 0.25 });
    assert.deepEqual(parseColor('rgb(300, -5, 0)'), { r: 255, g: 0, b: 0, a: 1 });
    assert.deepEqual(parseColor(' Transparent '), { r: 0, g: 0, b: 0, a: 0 });
    assert.deepEqual(parseColor('color(srgb 0.2 0.4 0.6)'), { r: 51, g: 102, b: 153, a: 1 });
    assert.deepEqual(parseColor('color(srgb 1 0 0 / 0.5)'), { r: 255, g: 0, b: 0, a: 0.5 });
    assert.deepEqual(parseColor('color(srgb 100% 50% 0% / 25%)'), { r: 255, g: 127.5, b: 0, a: 0.25 });
});

test('colors that are not hex rgb or srgb are left to the browser', () => {
    for (const value of ['#12345', '#GGG', 'red', 'hsl(0 0% 0%)', 'oklch(0.5 0.1 200)', 'color(display-p3 1 0 0)', 'color(srgb 1 0)', 'rgb(1, 2)', 'rgb(1, 2, 3, 4, 5)', 'rgb(a, b, c)']) {
        assert.equal(parseColor(value), null, value);
    }
});

test('lists are split only outside parentheses and quotes', () => {
    assert.deepEqual(splitTop('a, rgb(1, 2, 3) 4px, "x,y"'), ['a', 'rgb(1, 2, 3) 4px', '"x,y"']);
    assert.deepEqual(splitTop('rgb(1, 2, 3)  4px   5px', ' '), ['rgb(1, 2, 3)', '4px', '5px']);
    assert.deepEqual(splitTop(' , a ,, '), ['a']);
});

test('the content of a pseudo element is read from its quoted strings and their escapes', () => {
    assert.equal(contentText('"3"'), '3');
    assert.equal(contentText(`'a' "b"`), 'ab');
    assert.equal(contentText(`"x${BACKSLASH}2026 y"`), `x${ELLIPSIS}y`);
    assert.equal(contentText(`"a${BACKSLASH}"b"`), 'a"b');
    assert.equal(contentText('""'), '');
    for (const value of ['', 'none', 'normal', 'counter(x)', '"open', 'attr(data-count)']) {
        assert.equal(contentText(value), null, value);
    }
});

test('a gradient reads its direction and every position of its stops', () => {
    assert.deepEqual(parseGradient('linear-gradient(rgb(1, 2, 3) 1px, rgba(0, 0, 0, 0) 1px)'), {
        repeating: false,
        angle: 180,
        corner: null,
        stops: [{ color: 'rgb(1, 2, 3)', position: px(1) }, { color: 'rgba(0, 0, 0, 0)', position: px(1) }],
    });
    assert.deepEqual(parseGradient('repeating-linear-gradient(45deg, red 0px 4px, blue 4px 8px)'), {
        repeating: true,
        angle: 45,
        corner: null,
        stops: [{ color: 'red', position: px(0) }, { color: 'red', position: px(4) }, { color: 'blue', position: px(4) }, { color: 'blue', position: px(8) }],
    });
    assert.equal(parseGradient('linear-gradient(to right, red, blue)').angle, 90);
    assert.equal(parseGradient('linear-gradient(0.25turn, red 10%, blue)').angle, 90);
    assert.deepEqual(parseGradient('linear-gradient(0.25turn, red 10%, blue)').stops, [{ color: 'red', position: { value: 10, percent: true } }, { color: 'blue', position: null }]);
    const corner = parseGradient('linear-gradient(to top left, red, blue)');
    assert.equal(corner.angle, null);
    assert.equal(corner.corner, 'left top');
});

test('gradients the script cannot draw are left out', () => {
    for (const value of ['radial-gradient(red, blue)', 'linear-gradient(red calc(1px + 2px), blue)', 'linear-gradient(45deg)', 'none']) {
        assert.equal(parseGradient(value), null, value);
    }
});

test('the color space of a gradient is passed over before or after its direction', () => {
    const plain = parseGradient('repeating-linear-gradient(-45deg, color(srgb 0.1 0.45 0.9 / 0.35) 0px 2px, rgba(0, 0, 0, 0) 2px 7px)');
    assert.equal(plain.stops.length, 4);
    assert.deepEqual(parseGradient('repeating-linear-gradient(-45deg in srgb, color(srgb 0.1 0.45 0.9 / 0.35) 0px 2px, rgba(0, 0, 0, 0) 2px 7px)'), plain);
    assert.deepEqual(parseGradient('repeating-linear-gradient(in srgb -45deg, color(srgb 0.1 0.45 0.9 / 0.35) 0px 2px, rgba(0, 0, 0, 0) 2px 7px)'), plain);
    assert.equal(parseGradient('linear-gradient(to right in srgb, red, blue)').angle, 90);
    assert.equal(parseGradient('linear-gradient(in oklab to top left, red, blue)').corner, 'left top');
    assert.deepEqual(parseGradient('linear-gradient(in oklch longer hue, red, blue)'), parseGradient('linear-gradient(red, blue)'));
});

test('a gradient to a corner is at right angles to the line between the other corners', () => {
    near(cornerAngle('right top', 200, 100), Math.atan2(100, 200) * 180 / Math.PI);
    near(cornerAngle('right top', 100, 100), 45);
    near(cornerAngle('bottom right', 100, 100), 135);
    near(cornerAngle('bottom left', 100, 100), 225);
    near(cornerAngle('left top', 100, 100), 315);
});

test('stops without a position share the space between their neighbors and never go back', () => {
    const positions = (stops, length) => resolveStops(stops, length).map((stop) => stop.position);
    assert.deepEqual(positions([{ color: 'a', position: null }, { color: 'b', position: null }, { color: 'c', position: null }], 100), [0, 50, 100]);
    assert.deepEqual(positions([{ color: 'a', position: px(0) }, { color: 'b', position: null }, { color: 'c', position: null }, { color: 'd', position: px(30) }], 100), [0, 10, 20, 30]);
    assert.deepEqual(positions([{ color: 'a', position: px(0) }, { color: 'b', position: { value: 50, percent: true } }, { color: 'c', position: px(20) }], 100), [0, 50, 50]);
});

test('a gradient becomes bands that cover the length and blend only between different stops', () => {
    assert.deepEqual(gradientSegments([{ color: 'a', position: 5 }, { color: 'b', position: 15 }], 20, false), [
        { from: 0, to: 5, start: 'a', end: 'a', startAt: 0, endAt: 0 },
        { from: 5, to: 15, start: 'a', end: 'b', startAt: 0, endAt: 1 },
        { from: 15, to: 20, start: 'b', end: 'b', startAt: 0, endAt: 0 },
    ]);
    assert.deepEqual(gradientSegments([{ color: 'a', position: -5 }, { color: 'b', position: 5 }], 10, false), [
        { from: 0, to: 5, start: 'a', end: 'b', startAt: 0.5, endAt: 1 },
        { from: 5, to: 10, start: 'b', end: 'b', startAt: 0, endAt: 0 },
    ]);
});

test('a repeating gradient repeats its stops over the length and gives up past the stripe limit', () => {
    assert.deepEqual(gradientSegments([{ color: 'a', position: 0 }, { color: 'a', position: 2 }, { color: 'b', position: 2 }, { color: 'b', position: 4 }], 6, true), [
        { from: 0, to: 2, start: 'a', end: 'a', startAt: 0, endAt: 1 },
        { from: 2, to: 4, start: 'b', end: 'b', startAt: 0, endAt: 1 },
        { from: 4, to: 6, start: 'a', end: 'a', startAt: 0, endAt: 1 },
    ]);
    assert.deepEqual(gradientSegments([{ color: 'a', position: 5 }, { color: 'b', position: 5 }], 20, true), [{ from: 0, to: 20, start: 'b', end: 'b', startAt: 0, endAt: 0 }]);
    assert.equal(gradientSegments([{ color: 'a', position: 0 }, { color: 'b', position: 0.001 }], 100, true), null);
});

test('shadows read their offsets color and inset in any order', () => {
    assert.deepEqual(parseShadows('rgb(3, 155, 229) 0px 1px 0px 0px inset, inset 2px 3px rgb(1, 2, 3)'), [
        { inset: true, color: 'rgb(3, 155, 229)', x: 0, y: 1, blur: 0, spread: 0 },
        { inset: true, color: 'rgb(1, 2, 3)', x: 2, y: 3, blur: 0, spread: 0 },
    ]);
    assert.deepEqual(parseShadows('rgb(1, 2, 3) 1px 2px 3px 4px'), [{ inset: false, color: 'rgb(1, 2, 3)', x: 1, y: 2, blur: 3, spread: 4 }]);
    assert.deepEqual(parseShadows('none'), []);
});

test('corner radii shrink together when they overlap and never turn negative', () => {
    assert.deepEqual(fitRadii([[8, 8], [8, 8], [0, 0], [-1, 2]], { left: 0, top: 0, right: 10, bottom: 10 }), [[5, 5], [5, 5], [0, 0], [0, 1.25]]);
    assert.deepEqual(fitRadii([[2, 2], [2, 2], [2, 2], [2, 2]], { left: 0, top: 0, right: 10, bottom: 10 }), [[2, 2], [2, 2], [2, 2], [2, 2]]);
});

test('a rounded path curves only at the rounded corners', () => {
    const box = { left: 0, top: 0, right: 10, bottom: 10 };
    assert.equal(roundedPath(box, [[0, 0], [0, 0], [0, 0], [0, 0]]), 'M0 0H10V10H0V0Z');
    assert.equal(roundedPath(box, [[2, 2], [0, 0], [0, 0], [0, 0]]), 'M2 0H10V10H0V2C0 0.9 0.9 0 2 0Z');
});

test('a canvas can draw at a point only when the pixel reads back', () => {
    const pixels = new Map();
    const context = {
        fillStyle: '',
        fillRect(x, y) {
            pixels.set(`${x},${y}`, this.fillStyle);
        },
        getImageData(x, y) {
            return { data: pixels.get(`${x},${y}`) === '#010203' ? [1, 2, 3, 255] : [0, 0, 0, 0] };
        },
        clearRect(x, y) {
            pixels.delete(`${x},${y}`);
        },
    };

    assert.equal(canDrawAt(context, 5, 5), true);
    assert.equal(pixels.size, 0);
    assert.equal(canDrawAt({ ...context, getImageData: () => ({ data: [0, 0, 0, 0] }) }, 5, 5), false);
    assert.equal(canDrawAt({ ...context, getImageData: () => { throw new Error('The canvas is too large.'); } }, 5, 5), false);
});

test('the paper turns to the shape of the picture unless its orientation is given', () => {
    assert.equal(pageOrientation('auto', 200, 100), 'landscape');
    assert.equal(pageOrientation('auto', 100, 200), 'portrait');
    assert.equal(pageOrientation('auto', 100, 100), 'portrait');
    assert.equal(pageOrientation('portrait', 200, 100), 'portrait');
    assert.equal(pageOrientation('landscape', 100, 200), 'landscape');
});

test('the print style shows only the picture on paper and keeps each day of the schedule whole', () => {
    const style = printStyle('landscape');
    assert.ok(style.startsWith('@page { size: landscape; }'));
    assert.ok(style.includes('@media screen { .mussel-calendar-print { display: none !important; } }'));
    assert.ok(style.includes('body > :not(.mussel-calendar-print) { display: none !important; }'));
    assert.ok(style.includes('.mussel-calendar-print svg { display: block; width: 100%; height: auto; max-height: 100vh;'));
    assert.ok(style.includes('.mussel-calendar-print.mc-print-flow svg { max-height: none; break-inside: avoid; }'));
    assert.ok(printStyle('portrait').startsWith('@page { size: portrait; }'));
});
