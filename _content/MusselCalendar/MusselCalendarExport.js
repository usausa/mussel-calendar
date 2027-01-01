import { markColumns } from './MusselCalendar.js';

const SVG_NS = 'http://www.w3.org/2000/svg';
const ELLIPSIS = String.fromCharCode(0x2026);
const BACKSLASH = String.fromCharCode(92);
const SIDES = ['Top', 'Right', 'Bottom', 'Left'];
const CORNERS = ['TopLeft', 'TopRight', 'BottomRight', 'BottomLeft'];
const KAPPA = 0.5522847498;
const MAX_TILES = 4000;
const MAX_STRIPES = 4000;
const EVERYWHERE = { left: -Infinity, top: -Infinity, right: Infinity, bottom: Infinity };
const NUMBER = /^[-+]?(?:\d+\.?\d*|\.\d+)(?:e[-+]?\d+)?(?:px)?$/i;
const COPIED = [
    'display', 'position', 'top', 'right', 'bottom', 'left', 'z-index', 'box-sizing', 'width', 'height', 'min-width', 'min-height', 'max-width', 'max-height',
    'margin-top', 'margin-right', 'margin-bottom', 'margin-left', 'padding-top', 'padding-right', 'padding-bottom', 'padding-left',
    'border-top-width', 'border-right-width', 'border-bottom-width', 'border-left-width',
    'border-top-style', 'border-right-style', 'border-bottom-style', 'border-left-style',
    'border-top-color', 'border-right-color', 'border-bottom-color', 'border-left-color',
    'border-top-left-radius', 'border-top-right-radius', 'border-bottom-right-radius', 'border-bottom-left-radius',
    'background-color', 'background-image', 'background-size', 'background-position-x', 'background-position-y', 'background-repeat', 'background-origin', 'background-clip',
    'box-shadow', 'color', 'opacity', 'visibility', 'transform', 'transform-origin',
    'font-family', 'font-size', 'font-weight', 'font-style', 'font-stretch', 'line-height', 'letter-spacing', 'text-transform', 'text-align',
    'text-decoration-line', 'text-decoration-color', 'white-space', 'vertical-align', 'overflow-x', 'overflow-y', 'text-overflow',
    'flex-grow', 'flex-shrink', 'flex-basis', 'align-self', 'justify-self', 'order', 'grid-row-start', 'grid-row-end', 'grid-column-start', 'grid-column-end',
];
const results = new WeakMap();
let printing = null;

export async function exportView(root, id, format, background, fonts, scale, quality, startHour, endHour) {
    if (!root.isConnected) {
        return 0;
    }

    const pieces = capture(root, startHour, endHour, background, false);
    if (pieces === null) {
        return 0;
    }

    const piece = pieces[0];
    const result = addResult(root, id);
    const css = fonts ? await embedFonts(piece.families, new Map()) : '';
    const text = compose(piece, css);
    if (format === 'svg') {
        result.blob = new Blob([text], { type: 'image/svg+xml' });
    } else {
        const image = await rasterize(text, piece.width, piece.height, { format, scale, quality });
        if (image.tooLarge) {
            return -1;
        }

        result.blob = image.blob;
    }

    return 1;
}

function addResult(root, id) {
    const result = { blob: null };
    let stored = results.get(root);
    if (!stored) {
        stored = new Map();
        results.set(root, stored);
    }

    stored.set(id, result);
    return result;
}

export function takeExport(root, id) {
    const stored = results.get(root);
    const blob = stored?.get(id)?.blob ?? new Blob([]);
    stored?.delete(id);
    return blob;
}

export function dropExport(root, id) {
    results.get(root)?.delete(id);
}

export function printView(root, startHour, endHour, orientation) {
    if (!root.isConnected) {
        return;
    }

    const flow = root.querySelector('.mc-schedule') !== null;
    const pieces = capture(root, startHour, endHour, true, flow);
    if (pieces === null) {
        return;
    }

    endPrint();
    const container = document.createElement('div');
    container.className = flow ? 'mussel-calendar-print mc-print-flow' : 'mussel-calendar-print';
    container.setAttribute('aria-hidden', 'true');
    for (const piece of pieces) {
        const parsed = new DOMParser().parseFromString(compose(piece, ''), 'image/svg+xml').documentElement;
        container.append(document.importNode(parsed, true));
    }

    const width = pieces[0].width;
    const height = pieces.reduce((total, piece) => total + piece.height, 0);
    const style = document.createElement('style');
    style.textContent = printStyle(pageOrientation(orientation, width, height));
    document.head.append(style);
    document.body.append(container);
    const end = () => {
        if (printing?.container === container) {
            endPrint();
        }
    };
    printing = { container, style, end };
    window.addEventListener('afterprint', end);
    setTimeout(() => {
        if ((printing?.container === container) && (typeof window.print === 'function')) {
            window.print();
        }
    }, 0);
}

export function pageOrientation(orientation, width, height) {
    if ((orientation === 'portrait') || (orientation === 'landscape')) {
        return orientation;
    }

    return width > height ? 'landscape' : 'portrait';
}

export function printStyle(orientation) {
    return `@page { size: ${orientation}; }`
        + '@media screen { .mussel-calendar-print { display: none !important; } }'
        + '@media print {'
        + ' html, body { height: auto !important; min-height: 0 !important; overflow: visible !important; }'
        + ' body > :not(.mussel-calendar-print) { display: none !important; }'
        + ' .mussel-calendar-print { display: block !important; }'
        + ' .mussel-calendar-print svg { display: block; width: 100%; height: auto; max-height: 100vh; -webkit-print-color-adjust: exact; print-color-adjust: exact; }'
        + ' .mussel-calendar-print.mc-print-flow svg { max-height: none; break-inside: avoid; }'
        + ' }';
}

function endPrint() {
    if (printing === null) {
        return;
    }

    window.removeEventListener('afterprint', printing.end);
    printing.container.remove();
    printing.style.remove();
    printing = null;
}

export function num(value) {
    const rounded = Math.round(value * 100) / 100;
    return String(Object.is(rounded, -0) ? 0 : rounded);
}

function alpha(value) {
    return String(Math.round(value * 1000) / 1000);
}

export function escapeXml(text) {
    let result = '';
    for (const ch of String(text)) {
        const code = ch.codePointAt(0);
        if (((code < 32) && (code !== 9) && (code !== 10) && (code !== 13)) || ((code >= 0xD800) && (code <= 0xDFFF)) || (code === 0xFFFE) || (code === 0xFFFF)) {
            continue;
        }

        result += ch === '&' ? '&amp;' : ch === '<' ? '&lt;' : ch === '>' ? '&gt;' : ch === '"' ? '&quot;' : ch;
    }

    return result;
}

export function parseColor(text) {
    const value = String(text).trim().toLowerCase();
    if (value === 'transparent') {
        return { r: 0, g: 0, b: 0, a: 0 };
    }

    const hexMatch = /^#([0-9a-f]+)$/.exec(value);
    if (hexMatch) {
        let digits = hexMatch[1];
        if ((digits.length === 3) || (digits.length === 4)) {
            digits = [...digits].map((digit) => digit + digit).join('');
        }

        if ((digits.length !== 6) && (digits.length !== 8)) {
            return null;
        }

        const channel = (index) => parseInt(digits.slice(index, index + 2), 16);
        return { r: channel(0), g: channel(2), b: channel(4), a: digits.length === 8 ? channel(6) / 255 : 1 };
    }

    const srgbMatch = /^color\(srgb\s+([^)]*)\)$/.exec(value);
    if (srgbMatch) {
        const parts = srgbMatch[1].split(/[\s/]+/).filter((part) => part !== '');
        if ((parts.length < 3) || (parts.length > 4)) {
            return null;
        }

        const unit = (part) => part.endsWith('%') ? parseFloat(part) / 100 : parseFloat(part);
        return checked({ r: unit(parts[0]) * 255, g: unit(parts[1]) * 255, b: unit(parts[2]) * 255, a: parts.length === 4 ? unit(parts[3]) : 1 });
    }

    const functionMatch = /^rgba?\(([^)]*)\)$/.exec(value);
    if (!functionMatch) {
        return null;
    }

    const parts = functionMatch[1].split(/[\s,/]+/).filter((part) => part !== '');
    if ((parts.length < 3) || (parts.length > 4)) {
        return null;
    }

    const channel = (part) => part.endsWith('%') ? parseFloat(part) * 2.55 : parseFloat(part);
    const opacity = parts.length === 4 ? (parts[3].endsWith('%') ? parseFloat(parts[3]) / 100 : parseFloat(parts[3])) : 1;
    return checked({ r: channel(parts[0]), g: channel(parts[1]), b: channel(parts[2]), a: opacity });
}

function checked(color) {
    if (![color.r, color.g, color.b, color.a].every(Number.isFinite)) {
        return null;
    }

    return { r: clamp(color.r, 0, 255), g: clamp(color.g, 0, 255), b: clamp(color.b, 0, 255), a: clamp(color.a, 0, 1) };
}

export function splitTop(text, separator = ',') {
    const parts = [];
    let depth = 0;
    let quote = null;
    let current = '';
    for (const ch of String(text)) {
        if (quote !== null) {
            current += ch;
            if (ch === quote) {
                quote = null;
            }

            continue;
        }

        if ((ch === '"') || (ch === "'")) {
            quote = ch;
        } else if (ch === '(') {
            depth++;
        } else if (ch === ')') {
            depth--;
        } else if ((depth === 0) && (separator === ' ' ? isSpace(ch.charCodeAt(0)) : ch === separator)) {
            if (current.trim() !== '') {
                parts.push(current.trim());
            }

            current = '';
            continue;
        }

        current += ch;
    }

    if (current.trim() !== '') {
        parts.push(current.trim());
    }

    return parts;
}

export function contentText(value) {
    const text = String(value).trim();
    if ((text === '') || (text === 'none') || (text === 'normal')) {
        return null;
    }

    let result = '';
    let i = 0;
    while (i < text.length) {
        const quote = text[i];
        if ((quote !== '"') && (quote !== "'")) {
            return null;
        }

        i++;
        let closed = false;
        while (i < text.length) {
            const ch = text[i];
            if (ch === quote) {
                closed = true;
                i++;
                break;
            }

            if (ch === BACKSLASH) {
                const hex = /^[0-9a-fA-F]{1,6}/.exec(text.slice(i + 1));
                if (hex) {
                    result += String.fromCodePoint(parseInt(hex[0], 16));
                    i += 1 + hex[0].length;
                    if (isSpace(text.charCodeAt(i))) {
                        i++;
                    }
                } else {
                    result += text[i + 1] ?? '';
                    i += 2;
                }

                continue;
            }

            result += ch;
            i++;
        }

        if (!closed) {
            return null;
        }

        while (isSpace(text.charCodeAt(i))) {
            i++;
        }
    }

    return result;
}

export function parseGradient(text) {
    const match = /^(repeating-)?linear-gradient\(([\s\S]*)\)$/.exec(String(text).trim());
    if (!match) {
        return null;
    }

    const args = splitTop(match[2]);
    const gradient = { repeating: match[1] !== undefined, angle: 180, corner: null, stops: [] };
    const words = splitTop(args[0] ?? '', ' ');
    const space = words.indexOf('in');
    if (space >= 0) {
        words.splice(space, words[space + 3] === 'hue' ? 4 : 2);
        if (words.length === 0) {
            args.shift();
        } else {
            args[0] = words.join(' ');
        }
    }

    const head = args[0] ?? '';
    if (/^to\s/.test(head)) {
        const sides = head.slice(3).trim().split(/\s+/).sort().join(' ');
        const angles = { top: 0, right: 90, bottom: 180, left: 270 };
        if (sides in angles) {
            gradient.angle = angles[sides];
        } else {
            gradient.angle = null;
            gradient.corner = sides;
        }

        args.shift();
    } else {
        const angle = angleOf(head);
        if (angle !== null) {
            gradient.angle = angle;
            args.shift();
        }
    }

    for (const arg of args) {
        const parts = splitTop(arg, ' ');
        if ((parts.length === 0) || (lengthOf(parts[0]) !== null)) {
            continue;
        }

        const positions = parts.slice(1).map(lengthOf);
        if (positions.some((position) => position === null)) {
            return null;
        }

        if (positions.length === 0) {
            gradient.stops.push({ color: parts[0], position: null });
        }

        for (const position of positions) {
            gradient.stops.push({ color: parts[0], position });
        }
    }

    return gradient.stops.length === 0 ? null : gradient;
}

function angleOf(text) {
    const match = /^([-+]?(?:\d+\.?\d*|\.\d+)(?:e[-+]?\d+)?)(deg|grad|rad|turn)$/i.exec(text);
    if (!match) {
        return null;
    }

    const value = parseFloat(match[1]);
    switch (match[2].toLowerCase()) {
        case 'grad':
            return value * 0.9;
        case 'rad':
            return value * 180 / Math.PI;
        case 'turn':
            return value * 360;
        default:
            return value;
    }
}

function lengthOf(text) {
    const match = /^([-+]?(?:\d+\.?\d*|\.\d+)(?:e[-+]?\d+)?)(px|%)?$/i.exec(text);
    if (!match) {
        return null;
    }

    return { value: parseFloat(match[1]), percent: match[2] === '%' };
}

export function cornerAngle(corner, width, height) {
    const turn = Math.atan2(height, width) * 180 / Math.PI;
    switch (corner) {
        case 'right top':
            return turn;
        case 'bottom right':
            return 180 - turn;
        case 'bottom left':
            return 180 + turn;
        default:
            return 360 - turn;
    }
}

export function resolveStops(stops, length) {
    const resolved = stops.map((stop) => ({ color: stop.color, position: stop.position === null ? null : (stop.position.percent ? stop.position.value * length / 100 : stop.position.value) }));
    if (resolved[0].position === null) {
        resolved[0].position = 0;
    }

    if (resolved[resolved.length - 1].position === null) {
        resolved[resolved.length - 1].position = length;
    }

    let last = resolved[0].position;
    for (let i = 1; i < resolved.length; i++) {
        if (resolved[i].position === null) {
            let next = i + 1;
            while (resolved[next].position === null) {
                next++;
            }

            const from = last;
            const to = Math.max(resolved[next].position, from);
            for (let j = i; j < next; j++) {
                resolved[j].position = from + ((to - from) * (j - i + 1) / (next - i + 1));
            }
        }

        resolved[i].position = Math.max(resolved[i].position, last);
        last = resolved[i].position;
    }

    return resolved;
}

export function gradientSegments(stops, length, repeating) {
    const segments = [];
    const push = (from, to, start, end) => {
        const low = Math.max(from, 0);
        const high = Math.min(to, length);
        if (high > low) {
            const span = to - from;
            const at = (value) => Number.isFinite(span) && (span > 0) ? (value - from) / span : 0;
            segments.push({ from: low, to: high, start, end, startAt: at(low), endAt: at(high) });
        }
    };
    if (repeating) {
        const first = stops[0].position;
        const period = stops[stops.length - 1].position - first;
        if (!(period > 0)) {
            push(-Infinity, Infinity, stops[stops.length - 1].color, stops[stops.length - 1].color);
            return segments;
        }

        const low = Math.floor((0 - first - period) / period);
        const high = Math.ceil((length - first) / period);
        if ((high - low) * stops.length > MAX_STRIPES) {
            return null;
        }

        for (let k = low; k <= high; k++) {
            for (let i = 0; i < stops.length - 1; i++) {
                push(stops[i].position + (k * period), stops[i + 1].position + (k * period), stops[i].color, stops[i + 1].color);
            }
        }

        return segments;
    }

    push(-Infinity, stops[0].position, stops[0].color, stops[0].color);
    for (let i = 0; i < stops.length - 1; i++) {
        push(stops[i].position, stops[i + 1].position, stops[i].color, stops[i + 1].color);
    }

    push(stops[stops.length - 1].position, Infinity, stops[stops.length - 1].color, stops[stops.length - 1].color);
    return segments;
}

export function parseShadows(text) {
    if ((text === 'none') || (String(text).trim() === '')) {
        return [];
    }

    return splitTop(text).map((part) => {
        const shadow = { inset: false, color: 'currentcolor', lengths: [] };
        for (const token of splitTop(part, ' ')) {
            if (token === 'inset') {
                shadow.inset = true;
            } else if (NUMBER.test(token)) {
                shadow.lengths.push(parseFloat(token));
            } else {
                shadow.color = token;
            }
        }

        const [x = 0, y = 0, blur = 0, spread = 0] = shadow.lengths;
        return { inset: shadow.inset, color: shadow.color, x, y, blur, spread };
    });
}

export function fitRadii(radii, box) {
    const width = box.right - box.left;
    const height = box.bottom - box.top;
    const [tl, tr, br, bl] = radii;
    let factor = 1;
    const limit = (size, sum) => {
        if (sum > size) {
            factor = Math.min(factor, size / sum);
        }
    };
    limit(width, tl[0] + tr[0]);
    limit(width, bl[0] + br[0]);
    limit(height, tl[1] + bl[1]);
    limit(height, tr[1] + br[1]);
    return radii.map(([x, y]) => [Math.max(0, x * factor), Math.max(0, y * factor)]);
}

export function roundedPath(box, radii) {
    const [tl, tr, br, bl] = radii;
    const { left, top, right, bottom } = box;
    let d = `M${num(left + tl[0])} ${num(top)}H${num(right - tr[0])}`;
    if ((tr[0] > 0) && (tr[1] > 0)) {
        d += `C${num(right - tr[0] + (tr[0] * KAPPA))} ${num(top)} ${num(right)} ${num(top + tr[1] - (tr[1] * KAPPA))} ${num(right)} ${num(top + tr[1])}`;
    }

    d += `V${num(bottom - br[1])}`;
    if ((br[0] > 0) && (br[1] > 0)) {
        d += `C${num(right)} ${num(bottom - br[1] + (br[1] * KAPPA))} ${num(right - br[0] + (br[0] * KAPPA))} ${num(bottom)} ${num(right - br[0])} ${num(bottom)}`;
    }

    d += `H${num(left + bl[0])}`;
    if ((bl[0] > 0) && (bl[1] > 0)) {
        d += `C${num(left + bl[0] - (bl[0] * KAPPA))} ${num(bottom)} ${num(left)} ${num(bottom - bl[1] + (bl[1] * KAPPA))} ${num(left)} ${num(bottom - bl[1])}`;
    }

    d += `V${num(top + tl[1])}`;
    if ((tl[0] > 0) && (tl[1] > 0)) {
        d += `C${num(left)} ${num(top + tl[1] - (tl[1] * KAPPA))} ${num(left + tl[0] - (tl[0] * KAPPA))} ${num(top)} ${num(left + tl[0])} ${num(top)}`;
    }

    return `${d}Z`;
}

export function canDrawAt(context, x, y) {
    try {
        context.fillStyle = '#010203';
        context.fillRect(x, y, 1, 1);
        const probe = context.getImageData(x, y, 1, 1).data;
        context.clearRect(x, y, 1, 1);
        return (probe[0] === 1) && (probe[1] === 2) && (probe[2] === 3);
    } catch {
        return false;
    }
}

function capture(root, startHour, endHour, background, split) {
    const copy = prepare(root, startHour, endHour);
    if (copy === null) {
        return null;
    }

    try {
        const shared = { families: new Set(), ascents: new Map(), colors: new Map(), strikes: new Map(), context: null, prefix: `mussel-${Math.random().toString(36).slice(2, 8)}-`, count: 0 };
        const fill = background ? themeColor(root, shared) : null;
        const frames = split ? [...copy.element.querySelectorAll('.mc-schedule-day, .mc-schedule-empty')] : [];
        if (frames.length === 0) {
            frames.push(copy.element);
        }

        const pieces = [];
        for (const frame of frames) {
            const piece = drawFrame(frame, copy.element, shared, fill);
            if (piece !== null) {
                pieces.push(piece);
            }
        }

        return pieces.length === 0 ? null : pieces;
    } finally {
        copy.remove();
    }
}

function prepare(root, startHour, endHour) {
    const rect = root.getBoundingClientRect();
    const parent = root.parentNode;
    if ((rect.width < 1) || (rect.height < 1) || (parent === null)) {
        return null;
    }

    const live = root.querySelector('.mc-body');
    const visible = live === null ? null : { top: live.scrollTop, height: live.clientHeight };
    const element = root.cloneNode(true);
    const key = Math.random().toString(36).slice(2, 10);
    element.setAttribute('data-mc-export', key);
    const fixed = element.querySelector('.mc-month') !== null;
    force(element, {
        position: 'fixed',
        left: '-100000px',
        top: '0px',
        right: 'auto',
        bottom: 'auto',
        margin: '0px',
        width: `${rect.width}px`,
        'min-width': '0px',
        'max-width': 'none',
        height: fixed ? `${rect.height}px` : 'auto',
        'min-height': '0px',
        'max-height': 'none',
        'box-sizing': 'border-box',
        transform: 'none',
        'pointer-events': 'none',
    });
    for (const lane of element.querySelectorAll('.mc-allday')) {
        force(lane, { 'max-height': 'none' });
    }

    for (const list of element.querySelectorAll('.mc-schedule, .mc-year')) {
        force(list, { flex: 'none', height: 'auto', 'max-height': 'none', 'overflow-y': 'visible' });
    }

    for (const item of element.querySelectorAll('.mc-dragging')) {
        item.classList.remove('mc-dragging');
    }

    parent.insertBefore(element, root.nextSibling);
    const sheet = document.createElement('style');
    const copy = {
        element,
        remove() {
            element.remove();
            sheet.remove();
        },
    };
    const body = element.querySelector('.mc-body');
    if (body !== null) {
        const gridHeight = body.querySelector('.mc-columns')?.getBoundingClientRect().height ?? 0;
        const firstHour = Number(root.dataset.startHour);
        const hourHeight = gridHeight / (Number(root.dataset.endHour) - firstHour);
        const given = Number.isFinite(startHour) && Number.isFinite(endHour) && (endHour > startHour);
        const top = given ? (startHour - firstHour) * hourHeight : visible.top;
        const height = given ? (endHour - startHour) * hourHeight : Math.min(visible.height, gridHeight - visible.top);
        force(body, { flex: 'none', height: `${Math.max(height, 0)}px`, 'min-height': '0px', 'max-height': 'none', 'overflow-y': 'hidden' });
        body.scrollTop = top;
        markColumns(body);
        const first = body.getBoundingClientRect().top + body.clientTop;
        const last = first + body.clientHeight;
        const outside = [];
        for (const label of body.querySelectorAll('.mc-time')) {
            const box = label.getBoundingClientRect();
            if ((box.top < first) || (box.bottom > last)) {
                outside.push(label);
            }
        }

        const lowered = [];
        for (const item of body.querySelectorAll('.mc-event')) {
            const box = item.getBoundingClientRect();
            if ((box.top < first) && (box.bottom > first)) {
                lowered.push({ item, padding: first - box.top + parseFloat(getComputedStyle(item).paddingTop) });
            }
        }

        for (const label of outside) {
            label.remove();
        }

        for (const { item, padding } of lowered) {
            force(item, { 'padding-top': `${padding}px` });
        }
    }

    const created = [];
    for (const host of [element, ...element.querySelectorAll('*')]) {
        for (const which of ['::before', '::after']) {
            const style = getComputedStyle(host, which);
            const text = contentText(style.content);
            if ((text === null) || (style.display === 'none')) {
                continue;
            }

            const span = document.createElement('span');
            for (const name of COPIED) {
                span.style.setProperty(name, style.getPropertyValue(name));
            }

            span.textContent = text;
            created.push({ host, which, span });
        }
    }

    const scope = `[data-mc-export="${key}"]`;
    sheet.textContent = `${scope}::before, ${scope}::after, ${scope} *::before, ${scope} *::after { content: none !important; }`;
    document.head.append(sheet);
    for (const { host, which, span } of created) {
        if (which === '::before') {
            host.prepend(span);
        } else {
            host.append(span);
        }
    }

    if (body !== null) {
        const top = body.scrollTop;
        body.scrollTop = top;
    }

    return copy;
}

function force(element, properties) {
    for (const [name, value] of Object.entries(properties)) {
        element.style.setProperty(name, value, 'important');
    }
}

function drawFrame(frame, root, shared, fill) {
    const box = frame.getBoundingClientRect();
    if ((box.width < 1) || (box.height < 1)) {
        return null;
    }

    const width = Math.max(1, Math.ceil(box.width - 0.05));
    const height = Math.max(1, Math.ceil(box.height - 0.05));
    const state = {
        x: box.left,
        y: box.top,
        root,
        shared,
        parts: [],
        defs: [],
        keys: new Map(),
        stack: [{ bounds: null }],
        view: { left: 0, top: 0, right: width, bottom: height },
    };
    walkHtml(frame, state, []);
    const language = root.closest('[lang]')?.getAttribute('lang') ?? '';
    return { width, height, parts: state.parts, defs: state.defs, families: shared.families, fill, language };
}

function compose(piece, css) {
    const defs = (css ? `<style>${escapeXml(css)}</style>` : '') + piece.defs.join('');
    const language = piece.language === '' ? '' : ` xml:lang="${escapeXml(piece.language)}"`;
    let text = `<svg xmlns="${SVG_NS}"${language} width="${piece.width}" height="${piece.height}" viewBox="0 0 ${piece.width} ${piece.height}">`;
    if (defs !== '') {
        text += `<defs>${defs}</defs>`;
    }

    if (piece.fill !== null) {
        text += `<rect x="0" y="0" width="${piece.width}" height="${piece.height}" fill="${hex(piece.fill)}"/>`;
    }

    return `${text}${piece.parts.join('')}</svg>`;
}

function themeColor(root, shared) {
    const probe = document.createElement('div');
    probe.style.cssText = 'position:absolute;left:-100000px;top:0;width:1px;height:1px;background-color:Canvas';
    probe.style.colorScheme = getComputedStyle(document.documentElement).colorScheme;
    document.body.append(probe);
    const canvas = color(shared, getComputedStyle(probe).backgroundColor) ?? { r: 255, g: 255, b: 255, a: 1 };
    probe.remove();
    let result = { r: canvas.r, g: canvas.g, b: canvas.b, a: 1 };
    const chain = [];
    for (let element = root; element !== null; element = element.parentElement) {
        chain.unshift(element);
    }

    for (const element of chain) {
        const background = color(shared, getComputedStyle(element).backgroundColor);
        if ((background !== null) && (background.a > 0)) {
            result = {
                r: (background.r * background.a) + (result.r * (1 - background.a)),
                g: (background.g * background.a) + (result.g * (1 - background.a)),
                b: (background.b * background.a) + (result.b * (1 - background.a)),
                a: 1,
            };
        }
    }

    return result;
}

function walkHtml(element, state, decorations) {
    const style = getComputedStyle(element);
    if (style.display === 'none') {
        return;
    }

    const opacity = Number(style.opacity);
    if (!(opacity > 0)) {
        return;
    }

    const turn = turnOf(element, style, state);
    const rect = outputRect(element.getBoundingClientRect(), state);
    const contents = style.display === 'contents';
    const clip = !contents && ((style.overflowX !== 'visible') || (style.overflowY !== 'visible')) ? insetBox(rect, style, false) : null;
    if ((turn === null) && (clip !== null) && (intersection(rect, state.view) === null)) {
        return;
    }

    const outer = state.view;
    const turnIndex = turn === null ? -1 : open(state);
    if (turn !== null) {
        state.view = EVERYWHERE;
    }

    const index = open(state);
    const visible = style.visibility === 'visible';
    if (visible && !contents) {
        paintBox(state, style, rect, element === state.root);
    }

    const own = decorationsOf(style, inheritsDecorations(style) ? decorations : [], state);
    const contentIndex = open(state);
    if (clip !== null) {
        state.view = intersection(state.view, clip) ?? { left: 0, top: 0, right: 0, bottom: 0 };
    }

    for (const child of ordered(element, style)) {
        if (child.nodeType === Node.TEXT_NODE) {
            if (visible) {
                htmlText(child, element, style, state, own);
            }
        } else if (child instanceof HTMLElement) {
            walkHtml(child, state, own);
        }
    }

    state.view = outer;
    close(state, contentIndex, '', clip === null ? null : { rect: clip });
    close(state, index, opacity < 1 ? ` opacity="${alpha(opacity)}"` : '', null);
    if (turn !== null) {
        closeTurn(state, turnIndex, turn);
    }
}

function turnOf(element, style, state) {
    if ((style.transform === 'none') || (style.transform === '')) {
        return null;
    }

    let matrix;
    try {
        matrix = new DOMMatrix(style.transform);
    } catch {
        return null;
    }

    if (!matrix.is2D || ((matrix.a === 1) && (matrix.b === 0) && (matrix.c === 0) && (matrix.d === 1))) {
        return null;
    }

    const origin = style.transformOrigin.split(' ').map(parseFloat);
    element.style.setProperty('transform', 'none', 'important');
    const box = element.getBoundingClientRect();
    const x = box.left - state.x + (origin[0] || 0);
    const y = box.top - state.y + (origin[1] || 0);
    return {
        a: matrix.a,
        b: matrix.b,
        c: matrix.c,
        d: matrix.d,
        e: x + matrix.e - ((matrix.a * x) + (matrix.c * y)),
        f: y + matrix.f - ((matrix.b * x) + (matrix.d * y)),
    };
}

function inheritsDecorations(style) {
    return (style.position !== 'absolute') && (style.position !== 'fixed') && !style.display.startsWith('inline-') && (style.float === 'none');
}

function decorationsOf(style, inherited, state) {
    const line = style.textDecorationLine;
    if (!line || (line === 'none')) {
        return inherited;
    }

    const paint = colorPaint(state.shared, style.textDecorationColor, style, 1);
    if (paint === null) {
        return inherited;
    }

    return [...inherited, { through: line.includes('line-through'), under: line.includes('underline'), paint }];
}

function ordered(element, style) {
    const container = style.display.includes('flex') || style.display.includes('grid');
    const children = [];
    for (const child of element.childNodes) {
        let layer = 0;
        if (child.nodeType === Node.ELEMENT_NODE) {
            const childStyle = getComputedStyle(child);
            const positioned = childStyle.position !== 'static';
            const z = childStyle.zIndex === 'auto' ? null : parseInt(childStyle.zIndex, 10);
            if ((z !== null) && Number.isFinite(z) && (positioned || container)) {
                layer = z < 0 ? z : z === 0 ? 0.5 : z + 1;
            } else if (positioned) {
                layer = 0.5;
            }
        } else if (child.nodeType !== Node.TEXT_NODE) {
            continue;
        }

        children.push({ child, layer, index: children.length });
    }

    children.sort((first, second) => (first.layer - second.layer) || (first.index - second.index));
    return children.map((item) => item.child);
}

function htmlText(node, element, style, state, decorations) {
    const raw = node.data;
    let start = 0;
    let end = raw.length;
    while ((start < end) && isSpace(raw.charCodeAt(start))) {
        start++;
    }

    while ((end > start) && isSpace(raw.charCodeAt(end - 1))) {
        end--;
    }

    const fill = start === end ? null : colorPaint(state.shared, style.color, style, 1);
    if (fill === null) {
        return;
    }

    const range = document.createRange();
    range.setStart(node, start);
    range.setEnd(node, end);
    const rects = [...range.getClientRects()].filter((rect) => (rect.width > 0) && (rect.height > 0));
    if (rects.length === 0) {
        return;
    }

    const lines = rects.length === 1 ? [{ start, end, rect: rectOf(rects[0]) }] : lineRuns(node, start, end, range);
    const block = blockOf(element);
    const font = fontAttributes(style, state.shared);
    const ascent = ascentOf(style, state.shared);
    const size = parseFloat(style.fontSize);
    for (const line of lines) {
        if (intersection(outputRect(line.rect, state), state.view) === null) {
            continue;
        }

        let text = collapse(raw.slice(line.start, line.end));
        let x = line.rect.left;
        let anchor = '';
        let right = line.rect.right;
        const baseline = line.rect.top + ascent;
        const shortened = lines.length === 1 ? truncate(node, line, block, style, state.shared, range) : null;
        if (shortened !== null) {
            text = shortened.text + ELLIPSIS;
            right = shortened.right;
        } else {
            const align = alignOf(node, block);
            if (align === 'end') {
                x = line.rect.right;
                anchor = ' text-anchor="end"';
            } else if (align === 'middle') {
                x = (line.rect.left + line.rect.right) / 2;
                anchor = ' text-anchor="middle"';
            }
        }

        const bounds = { left: line.rect.left, top: baseline - (size * 0.8), right, bottom: baseline + (size * 0.25) };
        const content = escapeXml(transformText(text, style.textTransform));
        let markup = `<text x="${num(x - state.x)}" y="${num(baseline - state.y)}"${font}${anchor}${paintText('fill', fill)}>${content}</text>`;
        for (const decoration of decorations) {
            const thickness = Math.max(1, size / 14);
            if (decoration.through) {
                const y = baseline - strikeOf(style, state.shared, ascent);
                markup += `<rect x="${num(line.rect.left - state.x)}" y="${num(y - (thickness / 2) - state.y)}" width="${num(right - line.rect.left)}" height="${num(thickness)}"${paintText('fill', decoration.paint)}/>`;
            }

            if (decoration.under) {
                const y = baseline + Math.max(1, size * 0.1);
                markup += `<rect x="${num(line.rect.left - state.x)}" y="${num(y - state.y)}" width="${num(right - line.rect.left)}" height="${num(thickness)}"${paintText('fill', decoration.paint)}/>`;
            }
        }

        emit(state, markup, outputRect(bounds, state));
    }
}

function strikeOf(style, shared, ascent) {
    const key = fontShorthand(style);
    if (!shared.strikes.has(key)) {
        const context = canvasContext(shared);
        context.font = key;
        const height = context.measureText('x').actualBoundingBoxAscent;
        shared.strikes.set(key, Number.isFinite(height) && (height > 0) ? height / 2 : ascent / 3);
    }

    return shared.strikes.get(key);
}

function lineRuns(node, start, end, range) {
    const raw = node.data;
    const lines = [];
    let current = null;
    for (let i = start; i < end;) {
        const next = i + (raw.codePointAt(i) > 0xFFFF ? 2 : 1);
        if (!isSpace(raw.charCodeAt(i))) {
            range.setStart(node, i);
            range.setEnd(node, next);
            const rect = range.getBoundingClientRect();
            if ((rect.width > 0) || (rect.height > 0)) {
                if ((current === null) || (Math.abs(rect.top - current.rect.top) > (rect.height / 2))) {
                    current = { start: i, end: next, rect: rectOf(rect) };
                    lines.push(current);
                } else {
                    current.end = next;
                    current.rect = unite(current.rect, rectOf(rect));
                }
            }
        }

        i = next;
    }

    return lines;
}

function truncate(node, line, block, style, shared, range) {
    const blockStyle = getComputedStyle(block);
    if ((blockStyle.textOverflow !== 'ellipsis') || (blockStyle.overflowX === 'visible')) {
        return null;
    }

    const limit = block.getBoundingClientRect().right - parseFloat(blockStyle.borderRightWidth) - parseFloat(blockStyle.paddingRight);
    if (line.rect.right <= limit + 0.5) {
        return null;
    }

    const context = canvasContext(shared);
    context.font = fontShorthand(style);
    const available = limit - line.rect.left - context.measureText(ELLIPSIS).width;
    const raw = node.data;
    const stops = [];
    for (let i = line.start; i < line.end; i += raw.codePointAt(i) > 0xFFFF ? 2 : 1) {
        stops.push(i);
    }

    stops.push(line.end);
    let low = 1;
    let high = stops.length - 1;
    while (low < high) {
        const middle = Math.ceil((low + high) / 2);
        range.setStart(node, line.start);
        range.setEnd(node, stops[middle]);
        if (range.getBoundingClientRect().width <= available) {
            low = middle;
        } else {
            high = middle - 1;
        }
    }

    return { text: collapse(raw.slice(line.start, stops[low])), right: limit };
}

function blockOf(element) {
    let current = element;
    while (current.parentElement !== null) {
        const display = getComputedStyle(current).display;
        if ((display !== 'inline') && (display !== 'contents')) {
            return current;
        }

        current = current.parentElement;
    }

    return current;
}

function alignOf(node, block) {
    const align = getComputedStyle(block).textAlign;
    const end = (align === 'right') || (align === 'end') || (align === '-webkit-right');
    const middle = (align === 'center') || (align === '-webkit-center');
    if ((!end && !middle) || (collapse(block.textContent ?? '') !== collapse(node.data))) {
        return 'start';
    }

    return end ? 'end' : 'middle';
}

function ascentOf(style, shared) {
    const key = fontShorthand(style);
    if (!shared.ascents.has(key)) {
        const probe = document.createElement('div');
        probe.style.cssText = 'position:absolute;left:-100000px;top:0;visibility:hidden;white-space:nowrap;line-height:normal';
        probe.style.fontFamily = style.fontFamily;
        probe.style.fontSize = style.fontSize;
        probe.style.fontWeight = style.fontWeight;
        probe.style.fontStyle = style.fontStyle;
        probe.style.fontStretch = style.fontStretch;
        const text = document.createElement('span');
        text.textContent = 'Hg';
        const mark = document.createElement('span');
        mark.style.cssText = 'display:inline-block;width:0;height:0';
        probe.append(text, mark);
        document.body.append(probe);
        shared.ascents.set(key, mark.getBoundingClientRect().top - text.getBoundingClientRect().top);
        probe.remove();
    }

    return shared.ascents.get(key);
}

function fontShorthand(style) {
    return `${style.fontStyle} ${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
}

function fontAttributes(style, shared) {
    for (const family of style.fontFamily.split(',')) {
        shared.families.add(normalizeFamily(family));
    }

    let text = ` font-family="${escapeXml(style.fontFamily)}" font-size="${num(parseFloat(style.fontSize))}"`;
    if (style.fontWeight !== '400') {
        text += ` font-weight="${style.fontWeight}"`;
    }

    if (style.fontStyle !== 'normal') {
        text += ` font-style="${style.fontStyle}"`;
    }

    const spacing = parseFloat(style.letterSpacing);
    if (Number.isFinite(spacing) && (spacing !== 0)) {
        text += ` letter-spacing="${num(spacing)}"`;
    }

    return text;
}

function transformText(text, transform) {
    switch (transform) {
        case 'uppercase':
            return text.toUpperCase();
        case 'lowercase':
            return text.toLowerCase();
        case 'capitalize':
            return text.replace(/(^|\s)(\S)/g, (match, space, letter) => space + letter.toUpperCase());
        default:
            return text;
    }
}

function paintBox(state, style, rect, frame) {
    if ((rect.right <= rect.left) || (rect.bottom <= rect.top) || (intersection(rect, state.view) === null)) {
        return;
    }

    const widths = SIDES.map((side) => borderWidth(style, side));
    const radii = fitRadii(CORNERS.map((corner) => radiusOf(style.getPropertyValue(`border-${kebab(corner)}-radius`), rect)), rect);
    const padding = { left: rect.left + widths[3], top: rect.top + widths[0], right: rect.right - widths[1], bottom: rect.bottom - widths[2] };
    const inner = innerRadii(radii, widths);
    const boxes = { rect, radii, padding, inner, content: insetBox(rect, style, true) };
    let markup = '';
    if (!frame) {
        const background = colorPaint(state.shared, style.backgroundColor, style, 1);
        if (background !== null) {
            const area = areaOf(splitTop(style.backgroundClip).at(-1), boxes);
            markup += `<${shapeTag(area.box, area.radii)}${paintText('fill', background)}/>`;
        }
    }

    markup += imagesMarkup(state, style, boxes);
    markup += shadowsMarkup(state, style, boxes);
    markup += bordersMarkup(state, style, boxes, widths);
    if (markup !== '') {
        emit(state, markup, rect);
    }
}

function kebab(corner) {
    return corner.replace(/[A-Z]/g, (letter, index) => (index === 0 ? '' : '-') + letter.toLowerCase());
}

function borderWidth(style, side) {
    const kind = style[`border${side}Style`];
    return (kind === 'none') || (kind === 'hidden') ? 0 : parseFloat(style[`border${side}Width`]) || 0;
}

function radiusOf(value, rect) {
    const parts = String(value).trim().split(/\s+/);
    const resolve = (text, size) => text.endsWith('%') ? parseFloat(text) * size / 100 : parseFloat(text);
    const x = resolve(parts[0] ?? '0', rect.right - rect.left) || 0;
    const y = resolve(parts[1] ?? parts[0] ?? '0', rect.bottom - rect.top) || 0;
    return [Math.max(0, x), Math.max(0, y)];
}

function innerRadii(radii, widths) {
    const [top, right, bottom, left] = widths;
    const [tl, tr, br, bl] = radii;
    return [
        [Math.max(0, tl[0] - left), Math.max(0, tl[1] - top)],
        [Math.max(0, tr[0] - right), Math.max(0, tr[1] - top)],
        [Math.max(0, br[0] - right), Math.max(0, br[1] - bottom)],
        [Math.max(0, bl[0] - left), Math.max(0, bl[1] - bottom)],
    ];
}

function hasRadius(radii) {
    return radii.some(([x, y]) => (x > 0) && (y > 0));
}

function areaOf(name, boxes) {
    if (name === 'padding-box') {
        return { box: boxes.padding, radii: boxes.inner };
    }

    if (name === 'content-box') {
        const box = boxes.content;
        const radii = boxes.inner.map(([x, y], index) => {
            const horizontal = (index === 0) || (index === 3) ? box.left - boxes.padding.left : boxes.padding.right - box.right;
            const vertical = index < 2 ? box.top - boxes.padding.top : boxes.padding.bottom - box.bottom;
            return [Math.max(0, x - horizontal), Math.max(0, y - vertical)];
        });
        return { box, radii };
    }

    return { box: boxes.rect, radii: boxes.radii };
}

function shapeTag(box, radii) {
    return hasRadius(radii) ? `path d="${roundedPath(box, radii)}"` : `rect${rectAttributes(box)}`;
}

function imagesMarkup(state, style, boxes) {
    if ((style.backgroundImage === 'none') || (style.backgroundImage === '')) {
        return '';
    }

    const images = splitTop(style.backgroundImage);
    const sizes = splitTop(style.backgroundSize);
    const xs = splitTop(style.backgroundPositionX);
    const ys = splitTop(style.backgroundPositionY);
    const repeats = splitTop(style.backgroundRepeat);
    const origins = splitTop(style.backgroundOrigin);
    const clips = splitTop(style.backgroundClip);
    let markup = '';
    for (let i = images.length - 1; i >= 0; i--) {
        const gradient = parseGradient(images[i]);
        if (gradient === null) {
            continue;
        }

        const pick = (list) => list.length === 0 ? '' : list[i % list.length];
        const area = areaOf(pick(origins) || 'padding-box', boxes).box;
        const painted = areaOf(pick(clips) || 'border-box', boxes);
        const visible = intersection(painted.box, state.view);
        if (visible === null) {
            continue;
        }

        const tile = tileOf(pick(sizes), area);
        if (!(tile.width > 0) || !(tile.height > 0)) {
            continue;
        }

        const [repeatX, repeatY] = repeatOf(pick(repeats));
        const startX = area.left + positionOf(pick(xs), area.right - area.left - tile.width);
        const startY = area.top + positionOf(pick(ys), area.bottom - area.top - tile.height);
        const columns = repeatX ? tileStarts(startX, tile.width, visible.left, visible.right) : [startX];
        const rows = repeatY ? tileStarts(startY, tile.height, visible.top, visible.bottom) : [startY];
        if ((columns === null) || (rows === null) || (columns.length * rows.length > MAX_TILES)) {
            continue;
        }

        const solid = new Map();
        const blends = [];
        let slanted = false;
        let overflow = false;
        for (const top of rows) {
            for (const left of columns) {
                const cell = { left, top, right: left + tile.width, bottom: top + tile.height };
                if (intersection(cell, visible) === null) {
                    continue;
                }

                if (!inside(cell, painted.box)) {
                    overflow = true;
                }

                const bands = gradientBands(gradient, cell, state.shared);
                if (bands === null) {
                    continue;
                }

                for (const band of bands) {
                    slanted ||= band.slanted;
                    if (band.blend) {
                        blends.push(band);
                        continue;
                    }

                    const key = `${band.paint.value}|${band.paint.opacity}`;
                    const entry = solid.get(key) ?? { paint: band.paint, d: '' };
                    entry.d += band.d;
                    solid.set(key, entry);
                }
            }
        }

        let layer = '';
        for (const { paint, d } of solid.values()) {
            layer += `<path d="${d}"${paintText('fill', paint)}/>`;
        }

        for (const band of blends) {
            const id = define(state, `blend|${band.key}`, (id) => ({ markup: `<linearGradient id="${id}" gradientUnits="userSpaceOnUse" x1="${num(band.x1)}" y1="${num(band.y1)}" x2="${num(band.x2)}" y2="${num(band.y2)}"><stop offset="0"${stopColor(band.start)}/><stop offset="1"${stopColor(band.end)}/></linearGradient>` })).id;
            layer += `<path d="${band.d}" fill="url(#${id})"/>`;
        }

        if (layer === '') {
            continue;
        }

        if (slanted || overflow || hasRadius(painted.radii)) {
            const id = shapeClip(state, painted.box, painted.radii);
            layer = `<g clip-path="url(#${id})">${layer}</g>`;
        }

        markup += layer;
    }

    return markup;
}

function stopColor(color) {
    return ` stop-color="${hex(color)}"${color.a < 1 ? ` stop-opacity="${alpha(color.a)}"` : ''}`;
}

function tileOf(text, area) {
    const width = area.right - area.left;
    const height = area.bottom - area.top;
    const parts = splitTop(text || 'auto', ' ');
    if ((parts[0] === 'cover') || (parts[0] === 'contain')) {
        return { width, height };
    }

    const resolve = (part, size) => {
        if ((part === undefined) || (part === 'auto')) {
            return size;
        }

        const length = lengthOf(part);
        return length === null ? size : length.percent ? length.value * size / 100 : length.value;
    };
    return { width: resolve(parts[0], width), height: resolve(parts[1], height) };
}

function repeatOf(text) {
    const parts = splitTop(text || 'repeat', ' ');
    if (parts.length === 1) {
        switch (parts[0]) {
            case 'repeat-x':
                return [true, false];
            case 'repeat-y':
                return [false, true];
            case 'no-repeat':
                return [false, false];
            default:
                return [true, true];
        }
    }

    return parts.map((part) => part !== 'no-repeat');
}

function positionOf(text, free) {
    const part = splitTop(text || '0%', ' ').at(-1) ?? '0%';
    const length = lengthOf(part);
    if (length === null) {
        return part === 'center' ? free / 2 : (part === 'right') || (part === 'bottom') ? free : 0;
    }

    return length.percent ? length.value * free / 100 : length.value;
}

function tileStarts(start, size, low, high) {
    const first = start + (Math.floor((low - start) / size) * size);
    const count = Math.ceil((high - first) / size);
    if (!(count >= 0) || (count > MAX_TILES)) {
        return null;
    }

    return Array.from({ length: count }, (value, index) => first + (index * size));
}

function gradientBands(gradient, cell, shared) {
    const width = cell.right - cell.left;
    const height = cell.bottom - cell.top;
    const angle = gradient.angle ?? cornerAngle(gradient.corner, width, height);
    const radians = angle * Math.PI / 180;
    let dx = Math.sin(radians);
    let dy = -Math.cos(radians);
    if (Math.abs(dx) < 1e-9) {
        dx = 0;
    }

    if (Math.abs(dy) < 1e-9) {
        dy = 0;
    }

    const length = Math.abs(width * dx) + Math.abs(height * dy);
    if (!(length > 0)) {
        return [];
    }

    const sx = ((cell.left + cell.right) / 2) - (dx * length / 2);
    const sy = ((cell.top + cell.bottom) / 2) - (dy * length / 2);
    const stops = resolveStops(gradient.stops.map((stop) => ({ ...stop, color: color(shared, stop.color) })), length);
    if (stops.some((stop) => stop.color === null)) {
        return null;
    }

    const segments = gradientSegments(stops, length, gradient.repeating);
    if (segments === null) {
        return null;
    }

    const axis = (dx === 0) || (dy === 0);
    const reach = width + height;
    const bands = [];
    for (const segment of segments) {
        const start = segment.startAt === 0 ? segment.start : mix(segment.start, segment.end, segment.startAt);
        const end = segment.endAt === 1 ? segment.end : mix(segment.start, segment.end, segment.endAt);
        const same = sameColor(start, end);
        if (same && !(start.a > 0)) {
            continue;
        }

        const x1 = sx + (dx * segment.from);
        const y1 = sy + (dy * segment.from);
        const x2 = sx + (dx * segment.to);
        const y2 = sy + (dy * segment.to);
        let d;
        if (axis) {
            const box = dx === 0
                ? { left: cell.left, top: Math.min(y1, y2), right: cell.right, bottom: Math.max(y1, y2) }
                : { left: Math.min(x1, x2), top: cell.top, right: Math.max(x1, x2), bottom: cell.bottom };
            d = `M${num(box.left)} ${num(box.top)}H${num(box.right)}V${num(box.bottom)}H${num(box.left)}Z`;
        } else {
            const nx = -dy * reach;
            const ny = dx * reach;
            d = `M${num(x1 + nx)} ${num(y1 + ny)}L${num(x2 + nx)} ${num(y2 + ny)}L${num(x2 - nx)} ${num(y2 - ny)}L${num(x1 - nx)} ${num(y1 - ny)}Z`;
        }

        if (same) {
            bands.push({ d, slanted: !axis, blend: false, paint: { value: hex(start), opacity: start.a } });
        } else {
            const from = start.a > 0 ? start : { ...end, a: 0 };
            const to = end.a > 0 ? end : { ...start, a: 0 };
            bands.push({ d, slanted: !axis, blend: true, start: from, end: to, x1, y1, x2, y2, key: `${num(x1)},${num(y1)},${num(x2)},${num(y2)},${hex(from)},${from.a},${hex(to)},${to.a}` });
        }
    }

    return bands;
}

function shapeClip(state, box, radii) {
    const shape = shapeTag(box, radii);
    return define(state, `clip|${shape}`, (id) => ({ markup: `<clipPath id="${id}"><${shape}/></clipPath>` })).id;
}

function shadowsMarkup(state, style, boxes) {
    if ((style.boxShadow === 'none') || (style.boxShadow === '')) {
        return '';
    }

    const outer = roundedPath(boxes.padding, boxes.inner);
    let markup = '';
    for (const shadow of parseShadows(style.boxShadow).reverse()) {
        if (!shadow.inset || (shadow.blur > 0)) {
            continue;
        }

        const paint = colorPaint(state.shared, shadow.color, style, 1);
        if (paint === null) {
            continue;
        }

        const box = boxes.padding;
        const hole = {
            left: Math.max(box.left, box.left + shadow.x + shadow.spread),
            top: Math.max(box.top, box.top + shadow.y + shadow.spread),
            right: Math.min(box.right, box.right + shadow.x - shadow.spread),
            bottom: Math.min(box.bottom, box.bottom + shadow.y - shadow.spread),
        };
        if ((hole.right <= hole.left) || (hole.bottom <= hole.top)) {
            markup += `<path d="${outer}"${paintText('fill', paint)}/>`;
            continue;
        }

        const radii = fitRadii(boxes.inner.map(([x, y]) => [Math.max(0, x - shadow.spread), Math.max(0, y - shadow.spread)]), hole);
        markup += `<path d="${outer}${roundedPath(hole, radii)}" fill-rule="evenodd"${paintText('fill', paint)}/>`;
    }

    return markup;
}

function bordersMarkup(state, style, boxes, widths) {
    const paints = SIDES.map((side, index) => widths[index] > 0 ? colorPaint(state.shared, style[`border${side}Color`], style, 1) : null);
    if (paints.every((paint) => paint === null)) {
        return '';
    }

    const kinds = SIDES.map((side) => style[`border${side}Style`]);
    if (hasRadius(boxes.radii) && paints.every((paint) => (paint !== null) && (paint.value === paints[0].value) && (paint.opacity === paints[0].opacity)) && kinds.every((kind) => kind === 'solid')) {
        return `<path d="${roundedPath(boxes.rect, boxes.radii)}${roundedPath(boxes.padding, boxes.inner)}" fill-rule="evenodd"${paintText('fill', paints[0])}/>`;
    }

    const rect = boxes.rect;
    let markup = '';
    SIDES.forEach((side, index) => {
        const width = widths[index];
        const border = paints[index];
        if (border === null) {
            return;
        }

        const band = {
            left: side === 'Right' ? rect.right - width : rect.left,
            top: side === 'Bottom' ? rect.bottom - width : rect.top,
            right: side === 'Left' ? rect.left + width : rect.right,
            bottom: side === 'Top' ? rect.top + width : rect.bottom,
        };
        const kind = kinds[index];
        if ((kind === 'dashed') || (kind === 'dotted')) {
            const horizontal = (side === 'Top') || (side === 'Bottom');
            const middleX = (band.left + band.right) / 2;
            const middleY = (band.top + band.bottom) / 2;
            const dash = kind === 'dashed' ? width * 3 : width;
            const ends = horizontal
                ? ` x1="${num(band.left)}" y1="${num(middleY)}" x2="${num(band.right)}" y2="${num(middleY)}"`
                : ` x1="${num(middleX)}" y1="${num(band.top)}" x2="${num(middleX)}" y2="${num(band.bottom)}"`;
            markup += `<line${ends}${paintText('stroke', border)} stroke-width="${num(width)}" stroke-dasharray="${num(dash)} ${num(dash)}"/>`;
        } else {
            markup += `<rect${rectAttributes(band)}${paintText('fill', border)}/>`;
        }
    });
    return markup;
}

function colorPaint(shared, value, style, opacity) {
    const parsed = color(shared, String(value).toLowerCase() === 'currentcolor' ? style.color : value);
    return (parsed === null) || !((parsed.a * opacity) > 0) ? null : { value: hex(parsed), opacity: parsed.a * opacity };
}

function paintText(kind, value) {
    return ` ${kind}="${value.value}"${value.opacity < 1 ? ` ${kind}-opacity="${alpha(value.opacity)}"` : ''}`;
}

function color(shared, value) {
    if (!value) {
        return null;
    }

    if (!shared.colors.has(value)) {
        shared.colors.set(value, parseColor(value) ?? probeColor(shared, value));
    }

    return shared.colors.get(value);
}

function probeColor(shared, value) {
    if (!CSS.supports('color', value)) {
        return null;
    }

    const context = canvasContext(shared);
    context.clearRect(0, 0, 1, 1);
    context.fillStyle = value;
    context.fillRect(0, 0, 1, 1);
    const data = context.getImageData(0, 0, 1, 1).data;
    return { r: data[0], g: data[1], b: data[2], a: data[3] / 255 };
}

function canvasContext(shared) {
    if (shared.context === null) {
        const canvas = document.createElement('canvas');
        canvas.width = 1;
        canvas.height = 1;
        shared.context = canvas.getContext('2d', { willReadFrequently: true });
    }

    return shared.context;
}

function hex(value) {
    return `#${[value.r, value.g, value.b].map((channel) => Math.round(clamp(channel, 0, 255)).toString(16).padStart(2, '0')).join('').toUpperCase()}`;
}

function mix(from, to, t) {
    const opacity = from.a + ((to.a - from.a) * t);
    if (opacity <= 0) {
        return { r: 0, g: 0, b: 0, a: 0 };
    }

    const channel = (p, q) => ((p * from.a * (1 - t)) + (q * to.a * t)) / opacity;
    return { r: channel(from.r, to.r), g: channel(from.g, to.g), b: channel(from.b, to.b), a: opacity };
}

function sameColor(first, second) {
    return (hex(first) === hex(second)) && (Math.abs(first.a - second.a) < 0.001);
}

function collapse(text) {
    let result = '';
    let space = false;
    for (const ch of text) {
        if (isSpace(ch.charCodeAt(0))) {
            space = true;
            continue;
        }

        if (space && (result !== '')) {
            result += ' ';
        }

        space = false;
        result += ch;
    }

    return result;
}

function isSpace(code) {
    return (code === 32) || (code === 9) || (code === 10) || (code === 12) || (code === 13);
}

function clamp(value, low, high) {
    return Math.min(high, Math.max(low, value));
}

function define(state, key, build) {
    if (!state.keys.has(key)) {
        state.shared.count++;
        const id = `${state.shared.prefix}${state.shared.count}`;
        state.keys.set(key, null);
        const result = build(id);
        if (result !== null) {
            state.defs.push(result.markup);
            state.keys.set(key, { ...result, id });
        }
    }

    return state.keys.get(key);
}

function open(state) {
    state.parts.push('');
    state.stack.push({ bounds: null });
    return state.parts.length - 1;
}

function close(state, index, attributes, clip) {
    const frame = state.stack.pop();
    if (state.parts.length === index + 1) {
        state.parts.pop();
        return;
    }

    let bounds = frame.bounds;
    let text = attributes;
    if ((clip !== null) && (bounds !== null) && !inside(bounds, clip.rect)) {
        text += ` clip-path="url(#${shapeClip(state, clip.rect, [[0, 0], [0, 0], [0, 0], [0, 0]])})"`;
        bounds = intersection(bounds, clip.rect);
    }

    if (text !== '') {
        state.parts[index] = `<g${text}>`;
        state.parts.push('</g>');
    }

    add(state, bounds);
}

function closeTurn(state, index, matrix) {
    const frame = state.stack.pop();
    if (state.parts.length === index + 1) {
        state.parts.pop();
        return;
    }

    state.parts[index] = `<g transform="matrix(${[matrix.a, matrix.b, matrix.c, matrix.d].map((value) => String(Math.round(value * 10000) / 10000)).join(' ')} ${num(matrix.e)} ${num(matrix.f)})">`;
    state.parts.push('</g>');
    add(state, frame.bounds === null ? null : transformedRect(frame.bounds, matrix));
}

function emit(state, markup, bounds) {
    state.parts.push(markup);
    add(state, bounds);
}

function add(state, bounds) {
    if (bounds !== null) {
        const frame = state.stack[state.stack.length - 1];
        frame.bounds = unite(frame.bounds, bounds);
    }
}

function rectOf(rect) {
    return { left: rect.left, top: rect.top, right: rect.right, bottom: rect.bottom };
}

function outputRect(rect, state) {
    return { left: rect.left - state.x, top: rect.top - state.y, right: rect.right - state.x, bottom: rect.bottom - state.y };
}

function rectAttributes(rect) {
    return ` x="${num(rect.left)}" y="${num(rect.top)}" width="${num(rect.right - rect.left)}" height="${num(rect.bottom - rect.top)}"`;
}

function insetBox(rect, style, padding) {
    const edge = (side) => borderWidth(style, side) + (padding ? parseFloat(style[`padding${side}`]) || 0 : 0);
    return { left: rect.left + edge('Left'), top: rect.top + edge('Top'), right: rect.right - edge('Right'), bottom: rect.bottom - edge('Bottom') };
}

function unite(first, second) {
    if (first === null) {
        return second;
    }

    if (second === null) {
        return first;
    }

    return { left: Math.min(first.left, second.left), top: Math.min(first.top, second.top), right: Math.max(first.right, second.right), bottom: Math.max(first.bottom, second.bottom) };
}

function intersection(first, second) {
    if ((first === null) || (second === null)) {
        return null;
    }

    const result = { left: Math.max(first.left, second.left), top: Math.max(first.top, second.top), right: Math.min(first.right, second.right), bottom: Math.min(first.bottom, second.bottom) };
    return (result.right > result.left) && (result.bottom > result.top) ? result : null;
}

function inside(inner, outer) {
    return (inner.left >= outer.left - 0.5) && (inner.top >= outer.top - 0.5) && (inner.right <= outer.right + 0.5) && (inner.bottom <= outer.bottom + 0.5);
}

function transformedRect(rect, m) {
    let result = null;
    for (const [x, y] of [[rect.left, rect.top], [rect.right, rect.top], [rect.left, rect.bottom], [rect.right, rect.bottom]]) {
        const px = (m.a * x) + (m.c * y) + m.e;
        const py = (m.b * x) + (m.d * y) + m.f;
        result = unite(result, { left: px, top: py, right: px, bottom: py });
    }

    return result;
}

function normalizeFamily(name) {
    return name.trim().replace(/^['"]|['"]$/g, '').toLowerCase();
}

async function readDataUrl(url, base, cache) {
    const key = new URL(url, base).href;
    if (!cache.has(key)) {
        cache.set(key, (async () => {
            try {
                const response = await fetch(key, { mode: 'cors', credentials: 'same-origin' });
                if (!response.ok) {
                    return null;
                }

                const blob = await response.blob();
                return await new Promise((resolve) => {
                    const reader = new FileReader();
                    reader.onload = () => resolve(reader.result);
                    reader.onerror = () => resolve(null);
                    reader.readAsDataURL(blob);
                });
            } catch {
                return null;
            }
        })());
    }

    return cache.get(key);
}

async function fontFaceRules() {
    const result = [];
    const visit = (rules, base) => {
        for (const rule of rules) {
            if (rule instanceof CSSFontFaceRule) {
                result.push({ rule, base });
            } else if (rule instanceof CSSImportRule) {
                try {
                    if (rule.styleSheet) {
                        visit(rule.styleSheet.cssRules, rule.styleSheet.href ?? base);
                    }
                } catch {
                }
            } else if (rule.cssRules) {
                visit(rule.cssRules, base);
            }
        }
    };
    for (const sheet of document.styleSheets) {
        const base = sheet.href ?? document.baseURI;
        let rules = null;
        try {
            rules = sheet.cssRules;
        } catch {
            rules = null;
        }

        if (rules) {
            visit(rules, base);
            continue;
        }

        if (!sheet.href) {
            continue;
        }

        try {
            const response = await fetch(sheet.href, { mode: 'cors' });
            if (response.ok) {
                const parsed = new CSSStyleSheet();
                parsed.replaceSync((await response.text()).replace(/@import[^;]*;/g, ''));
                visit(parsed.cssRules, sheet.href);
            }
        } catch {
        }
    }

    return result;
}

async function embedFonts(families, cache) {
    if (families.size === 0) {
        return '';
    }

    const ranges = (value) => (value || 'U+0-10FFFF').replace(/\s+/g, '').toLowerCase();
    const loaded = new Set();
    for (const face of document.fonts ?? []) {
        if (face.status === 'loaded') {
            loaded.add(`${normalizeFamily(face.family)}|${ranges(face.unicodeRange)}`);
        }
    }

    const faces = [];
    for (const { rule, base } of await fontFaceRules()) {
        const family = rule.style.getPropertyValue('font-family');
        const range = rule.style.getPropertyValue('unicode-range');
        if (!families.has(normalizeFamily(family)) || !loaded.has(`${normalizeFamily(family)}|${ranges(range)}`)) {
            continue;
        }

        const sources = [...rule.style.getPropertyValue('src').matchAll(/url\(\s*(['"]?)(.*?)\1\s*\)\s*(?:format\(\s*(['"]?)(.*?)\3\s*\))?/g)]
            .map((match) => ({ url: match[2], format: match[4] ?? '' }));
        const source = sources.find((x) => x.format === 'woff2') ?? sources[0];
        const data = source ? await readDataUrl(source.url, base, cache) : null;
        if (!data) {
            continue;
        }

        const descriptors = ['font-weight', 'font-style', 'font-stretch', 'unicode-range']
            .map((name) => [name, rule.style.getPropertyValue(name)])
            .filter(([, value]) => value)
            .map(([name, value]) => `${name}:${value};`)
            .join('');
        faces.push(`@font-face{font-family:${family};src:url(${data})${source.format ? ` format("${source.format}")` : ''};${descriptors}}`);
    }

    return faces.join('');
}

async function rasterize(text, width, height, options) {
    const scale = options.scale > 0 ? options.scale : 1;
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(width * scale));
    canvas.height = Math.max(1, Math.round(height * scale));
    const context = canvas.getContext('2d');
    if (!context || (canvas.width !== Math.max(1, Math.round(width * scale))) || (canvas.height !== Math.max(1, Math.round(height * scale)))) {
        return { tooLarge: true };
    }

    if (!canDrawAt(context, canvas.width - 1, canvas.height - 1)) {
        return { tooLarge: true };
    }

    const url = URL.createObjectURL(new Blob([text], { type: 'image/svg+xml' }));
    try {
        const image = new Image();
        image.src = url;
        await image.decode();
        context.drawImage(image, 0, 0, canvas.width, canvas.height);
    } finally {
        URL.revokeObjectURL(url);
    }

    const blob = await new Promise((resolve) => canvas.toBlob(resolve, `image/${options.format}`, options.quality));
    return blob ? { blob } : { tooLarge: true };
}
