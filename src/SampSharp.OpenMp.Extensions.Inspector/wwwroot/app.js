'use strict';

// Values come from the game mode (player names, for one), so they are only ever set as text.
function el(tag, props, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props || {})) {
    if (key === 'class') node.className = value;
    else if (key.startsWith('on')) node.addEventListener(key.slice(2), value);
    else node[key] = value;
  }
  node.append(...children.flat(Infinity).filter(x => x !== null && x !== undefined && x !== false));
  return node;
}

// Replaces the content only when it differs, so refreshing keeps the focus, hover and selection.
function fill(target, ...children) {
  const next = target.cloneNode(false);
  next.append(...children.flat(Infinity).filter(Boolean));
  if (next.innerHTML === target.innerHTML) return;
  if (!getSelection().isCollapsed && target.contains(getSelection().anchorNode)) return;
  target.replaceChildren(...next.childNodes);
}

async function get(url) {
  const response = await fetch(url);
  if (response.status === 404) return null;
  if (!response.ok) throw new Error('HTTP ' + response.status);
  return response.json();
}

async function post(url, body) {
  const response = await fetch(url, {
    method: 'POST',
    headers: { 'X-Inspector': '1', 'Content-Type': 'application/json' },
    body: JSON.stringify(body || {})
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    alert(problem?.error || 'The server refused the change (HTTP ' + response.status + ').');
  }
  refresh();
}

const entityLink = (handle, ...content) => el('a', { href: '#/entities/' + handle }, ...content);
const time = value => new Date(value).toLocaleTimeString('en-GB');
const number = value => value.toLocaleString('en-GB', { maximumFractionDigits: 1 });

const precise = value => value.toLocaleString('en-GB', { maximumFractionDigits: 3 });

function duration(seconds) {
  const s = Math.floor(seconds);
  return `${Math.floor(s / 3600)}h ${Math.floor(s / 60) % 60}m ${s % 60}s`;
}

function card(title, ...content) {
  return el('section', { class: 'card' }, el('header', {}, el('h2', { textContent: title })), ...content);
}

function table(headings, rows) {
  return el('table', {},
    el('thead', {}, el('tr', {}, headings.map(h => el('th', { textContent: h.replace('#', ''), class: h.startsWith('#') ? 'number' : '' })))),
    el('tbody', {}, rows));
}

let modifications = false;

// Values which the page keeps reading, whichever page is open, to show how they change.
const watches = new Map();
const maxSamples = 300;
let sampling = false;

const watchKey = (handle, component, index, member) => `${handle}|${component}|${index}|${member}`;

function watchButton(entity, component, index, member) {
  const key = watchKey(entity.handle, component.fullType, index, member.name);
  const button = el('button', { class: 'edit' + (watches.has(key) ? ' on' : ''), textContent: '◉', title: 'Watch' });
  button.addEventListener('click', () => {
    if (!watches.delete(key)) {
      watches.set(key, {
        handle: entity.handle, label: entity.label, component: component.fullType, type: component.type, index,
        member: member.name, samples: [{ time: Date.now(), value: member.value }]
      });
    }
    button.classList.toggle('on', watches.has(key));
  });
  return button;
}

async function sample() {
  if (sampling || !watches.size) return;
  sampling = true;
  try {
    for (const handle of new Set([...watches.values()].map(w => w.handle))) {
      const entity = await get('/api/entities/' + handle);
      for (const watch of watches.values()) {
        if (watch.handle !== handle) continue;
        const member = entity?.components.filter(c => c.fullType === watch.component)[watch.index]
          ?.members.find(m => m.name === watch.member);
        watch.samples.push({ time: Date.now(), value: member ? member.value : '(gone)' });
        if (watch.samples.length > maxSamples) watch.samples.shift();
      }
    }
  } finally {
    sampling = false;
  }
}

// A line over the samples which are numbers.
function graph(samples) {
  const svg = (tag, attributes) => {
    const node = document.createElementNS('http://www.w3.org/2000/svg', tag);
    for (const [key, value] of Object.entries(attributes)) node.setAttribute(key, value);
    return node;
  };
  const values = samples.map(s => Number(s.value));
  const min = Math.min(...values), max = Math.max(...values);
  const start = samples[0].time, span = Math.max(1, samples[samples.length - 1].time - start);
  const points = samples.map((s, i) =>
    `${600 * (s.time - start) / span},${max === min ? 30 : 58 - 56 * (values[i] - min) / (max - min)}`).join(' ');
  const root = svg('svg', { viewBox: '0 0 600 60', preserveAspectRatio: 'none', class: 'graph' });
  root.append(svg('polyline', { points }));
  return el('div', {}, root, el('div', { class: 'muted', textContent: `min ${precise(min)}, max ${precise(max)}, over ${duration(span / 1000)}` }));
}

function watchCard(key, watch) {
  const last = watch.samples[watch.samples.length - 1];
  const numeric = watch.samples.every(s => s.value.trim() !== '' && Number.isFinite(Number(s.value)));
  const changes = watch.samples.filter((s, i) => i === 0 || s.value !== watch.samples[i - 1].value).slice(-10).reverse();
  return el('section', { class: 'card watch-card' },
    el('header', {},
      el('h2', {}, entityLink(watch.handle, watch.label), ` · ${watch.type}.${watch.member}`),
      el('button', { textContent: 'Remove', onclick: () => { watches.delete(key); refresh(true); } })),
    el('div', { class: 'watch' }, el('b', { class: 'mono', textContent: last.value }),
      numeric ? graph(watch.samples) : el('table', {}, el('tbody', {}, changes.map(s => el('tr', {},
        el('td', { class: 'muted mono name', textContent: time(s.time) }), el('td', { class: 'mono', textContent: s.value })))))));
}

const pages = {
  overview(root) {
    const page = el('div', { class: 'page' });
    root.append(page);
    return async () => {
      const o = await get('/api/overview');
      modifications = o.allowModifications;
      const stat = (label, value) => el('div', { class: 'stat' }, el('b', { textContent: value }), el('span', { class: 'muted', textContent: label }));
      const max = Math.max(1, ...o.topComponents.map(c => c.count));
      fill(page,
        el('div', { class: 'stats' },
          stat('Entities', number(o.entities)), stat('Root entities', number(o.rootEntities)),
          stat('Components', number(o.components)), stat('Players', number(o.players)),
          stat('Ticks per second', number(o.ticksPerSecond)), stat('Longest tick (ms)', number(o.longestTickMilliseconds)),
          stat('Managed memory (MB)', number(o.managedMemoryMegabytes)), stat('Uptime', duration(o.uptimeSeconds))),
        card('Most used components', table(['Component', '#Count', ''], o.topComponents.map(c => el('tr', {},
          el('td', {}, el('a', { href: '#/entities?type=' + encodeURIComponent(c.fullName), textContent: c.name })),
          el('td', { class: 'number', textContent: number(c.count) }),
          el('td', {}, el('div', { class: 'bar', style: `width:${100 * c.count / max}%` })))))),
        card('Server', el('table', {}, el('tbody', {}, [
          ['Game mode', o.gameMode], ['Environment', o.environment], ['Runtime', o.runtime],
          ['Garbage collections (gen 0 / 1 / 2)', o.garbageCollections.join(' / ')],
          ['Modifications', o.allowModifications ? 'allowed' : 'read-only']
        ].map(([k, v]) => el('tr', {}, el('td', { class: 'name', textContent: k }), el('td', { textContent: v })))))));
    };
  },

  entities(root, argument, params) {
    const expanded = state.expanded;
    let selected = argument ? Number(argument) : null;
    const search = el('input', { type: 'search', id: 'search', placeholder: 'Search component, property or value  (/)', value: state.query });
    const type = el('select', { title: 'Only entities with this component' });
    type.append(el('option', { value: '', textContent: 'All components' }));
    const list = el('div', { class: 'scroll' });
    const detail = el('section', { class: 'detail' });
    root.append(el('div', { class: 'split' }, el('aside', { class: 'sidebar' }, el('div', { class: 'toolbar' }, search, type), list), detail));

    let wanted = params.get('type') || '';
    get('/api/types').then(types => {
      type.append(...types.map(t => el('option', { value: t.fullName, textContent: `${t.name} (${t.count})` })));
      type.value = wanted;
    });
    search.addEventListener('input', () => { state.query = search.value; refresh(true); });
    type.addEventListener('change', () => { wanted = type.value; refresh(true); });

    const item = (handle, ...content) => el('a', { class: 'item' + (handle === selected ? ' selected' : ''), href: '#/entities/' + handle }, ...content);

    async function branch(parent) {
      const limit = state.limits.get(parent) || 200;
      const data = await get(`/api/entities?limit=${limit}${parent === null ? '' : '&parent=' + parent}`);
      if (!data) return null;
      const items = [];
      for (const node of data.items) {
        const open = expanded.has(node.handle);
        const toggle = el('button', { class: 'toggle', textContent: node.childCount ? (open ? '▾' : '▸') : '' });
        if (node.childCount) toggle.dataset.toggle = node.handle;
        const tags = node.components.filter(c => !node.label.startsWith(c)).map(c => el('span', { class: 'tag', textContent: c }));
        items.push(el('li', {}, el('div', { class: 'row' }, toggle, item(node.handle, node.label, tags)),
          open && node.childCount ? await branch(node.handle) : null));
      }
      if (data.total > data.items.length) {
        const more = el('button', { textContent: `Show more (${data.total - data.items.length} left)` });
        more.dataset.more = parent ?? '';
        items.push(el('li', {}, more));
      }
      return el('ul', {}, items);
    }

    // Delegated, so the buttons keep working when an unchanged tree is left in place.
    list.addEventListener('click', event => {
      const { toggle, more } = event.target.dataset;
      if (toggle !== undefined) {
        const handle = Number(toggle);
        expanded.has(handle) ? expanded.delete(handle) : expanded.add(handle);
      } else if (more !== undefined) {
        const parent = more === '' ? null : Number(more);
        state.limits.set(parent, (state.limits.get(parent) || 200) + 200);
      } else return;
      refresh(true);
    });

    let shown = null, rendered = null, previous = new Map();
    let listed = null, listedAt = 0;

    function details(entity) {
      const values = new Map();
      const seen = {};
      const cards = entity.components.map(component => {
        const index = seen[component.fullType] = (seen[component.fullType] ?? -1) + 1;
        const rows = component.members.map(member => {
          const key = `${component.fullType}[${index}].${member.name}`;
          values.set(key, member.value);
          const changed = shown === entity.handle && previous.has(key) && previous.get(key) !== member.value;
          const cell = el('td', { class: 'mono' + (member.error ? ' error' : '') + (changed ? ' changed' : '') },
            member.link ? entityLink(member.link, member.value) : member.value);
          if (modifications && member.editable) {
            cell.append(' ', el('button', { class: 'edit', textContent: '✎', title: 'Change', onclick: () => edit(cell, entity.handle, component.fullType, index, member) }));
          }
          if (!member.error) cell.append(' ', watchButton(entity, component, index, member));
          return el('tr', {}, el('td', { class: 'name mono', textContent: member.name }), cell, el('td', { class: 'type', textContent: member.type }));
        });
        const id = entity.handle + component.fullType + index;
        const panel = el('details', { class: 'card', open: !state.collapsed.has(id) },
          el('summary', {}, el('h2', { textContent: component.type, title: component.fullType })),
          el('table', {}, el('tbody', {}, rows)));
        panel.addEventListener('toggle', () => panel.open ? state.collapsed.delete(id) : state.collapsed.add(id));
        return panel;
      });
      shown = entity.handle;
      previous = values;

      return [
        el('div', { class: 'crumbs' }, entity.path.map(p => [entityLink(p.handle, p.label), ' › '])),
        el('div', { class: 'toolbar' }, el('h1', { textContent: entity.label }),
          el('button', { textContent: 'Copy JSON', onclick: () => navigator.clipboard.writeText(JSON.stringify(entity, null, 2)) }),
          modifications && el('button', { class: 'danger', textContent: 'Destroy', onclick: () => {
            if (confirm(`Destroy ${entity.label} and its children?`)) post(`/api/entities/${entity.handle}/destroy`);
          } })),
        ...cards,
        entity.history.length ? el('section', { class: 'card' }, el('header', {}, el('h2', { textContent: 'Timeline' })),
          el('table', {}, el('tbody', {}, entity.history.slice().reverse().map(h => el('tr', {},
            el('td', { class: 'muted mono name', textContent: time(h.time) }),
            el('td', { textContent: h.added ? 'added' : 'destroyed', class: h.added ? '' : 'error' }),
            el('td', { class: 'mono', textContent: h.component })))))) : null
      ];
    }

    function edit(cell, handle, component, index, member) {
      const input = member.options
        ? el('select', {}, member.options.map(o => el('option', { textContent: o, selected: o === member.value })))
        : el('input', { value: member.value });
      const save = () => { state.editing = false; rendered = null; post(`/api/entities/${handle}/set`, { component, index, member: member.name, value: input.value }); };
      const cancel = () => { state.editing = false; rendered = null; refresh(true); };
      input.addEventListener('keydown', e => { if (e.key === 'Enter') save(); if (e.key === 'Escape') cancel(); });
      state.editing = true;
      cell.replaceChildren(input, ' ', el('button', { textContent: 'Save', onclick: save }), ' ', el('button', { textContent: 'Cancel', onclick: cancel }));
      input.focus();
    }

    return async manual => {
      const query = state.query.trim();
      // A search reads every component, so it only runs when asked for.
      // The tree visits the server less while the stream tells when it changes.
      const stale = !live || listed !== structure || Date.now() - listedAt > slowRefresh;
      if (manual || (!(query || wanted) && stale)) {
        listed = structure;
        listedAt = Date.now();
        if (query || wanted) {
          const found = await get(`/api/search?q=${encodeURIComponent(query)}${wanted ? '&type=' + encodeURIComponent(wanted) : ''}`);
          fill(list, found.length
            ? el('ul', {}, found.map(r => el('li', {}, item(r.handle, r.label, r.match && el('div', { class: 'muted', textContent: r.match })))))
            : el('p', { class: 'muted', textContent: 'Nothing found.' }));
        } else {
          const tree = await branch(null);
          fill(list, tree.childNodes.length ? tree : el('p', { class: 'muted', textContent: 'There are no entities.' }));
        }
      }
      for (const a of list.querySelectorAll('a.item')) a.classList.toggle('selected', a.hash === '#/entities/' + selected);
      if (state.editing) return;
      if (selected === null) {
        fill(detail, el('p', { class: 'muted', textContent: 'Select an entity.' }));
        return;
      }
      const entity = await get('/api/entities/' + selected);
      if (!entity) rendered = null;
      if (!entity) fill(detail, el('p', { class: 'muted', textContent: 'This entity no longer exists.' }));
      else if (JSON.stringify(entity) !== rendered && (getSelection().isCollapsed || shown !== entity.handle)) {
        // Only rebuilt on a change, so buttons stay put and a highlight stays visible.
        rendered = JSON.stringify(entity);
        const scroll = detail.scrollTop;
        detail.replaceChildren(...details(entity).filter(Boolean));
        detail.scrollTop = scroll;
      }
    };
  },

  types(root) {
    const body = el('div', { class: 'page' });
    root.append(body);
    return async () => {
      const types = await get('/api/types');
      fill(body, card('Components', table(['Component', 'Type', '#Count'], types.map(t => el('tr', {},
        el('td', {}, el('a', { href: '#/entities?type=' + encodeURIComponent(t.fullName), textContent: t.name })),
        el('td', { class: 'muted mono', textContent: t.fullName }),
        el('td', { class: 'number', textContent: number(t.count) }))))));
    };
  },

  systems(root) {
    const filter = el('input', { type: 'search', id: 'search', placeholder: 'Filter systems, events and timers  (/)' });
    const body = el('div');
    root.append(el('div', { class: 'page' }, el('div', { class: 'toolbar' }, filter), body));
    let systems, timings = [];
    const draw = () => {
      const query = filter.value.toLowerCase();
      fill(body,
        card('Time spent on events', table(['Event', '#Raised', '#Total (ms)', '#Average (ms)', '#Longest (ms)'], timings
          .filter(t => t.name.toLowerCase().includes(query))
          .map(t => el('tr', {},
            el('td', { class: 'mono', textContent: t.name }),
            [t.count, t.totalMilliseconds, t.averageMilliseconds, t.longestMilliseconds]
              .map((v, i) => el('td', { class: 'number', textContent: i ? precise(v) : number(v) })))))),
        card('Systems', table(['System', 'Events', 'Timers'], (systems || [])
          .filter(s => JSON.stringify(s).toLowerCase().includes(query))
          .map(s => el('tr', {},
            el('td', { title: s.fullName }, s.name, s.ticking && el('span', { class: 'tag', textContent: 'ticking' })),
            el('td', { class: 'mono' }, s.events.map(e => el('div', { textContent: e }))),
            el('td', { class: 'mono' }, s.timers.map(t => el('div', { textContent: `${t.method} (${number(t.interval)} ms)` }))))))));
    };
    filter.addEventListener('input', draw);
    return async () => {
      systems ??= await get('/api/systems');
      timings = await get('/api/timings');
      draw();
    };
  },

  watches(root) {
    const body = el('div', { class: 'page' });
    root.append(body);
    let drawn = null;
    return async manual => {
      const state = JSON.stringify([...watches.values()]);
      // Only rebuilt on a change, so the buttons stay put.
      if (!manual && state === drawn) return;
      drawn = state;
      body.replaceChildren(...(watches.size
        ? [...watches].map(([key, watch]) => watchCard(key, watch))
        : [el('p', { class: 'muted', textContent: 'Nothing is watched. Use ◉ next to a value of an entity.' })]));
    };
  },

  mcp(root) {
    const body = el('div', { class: 'page' });
    root.append(body);
    let built = false;

    const snippet = text => {
      const button = el('button', { textContent: 'Copy', onclick: async () => {
        await navigator.clipboard.writeText(text);
        button.textContent = 'Copied';
        setTimeout(() => { button.textContent = 'Copy'; }, 1500);
      } });
      return el('div', { class: 'snippet' }, el('pre', { class: 'mono', textContent: text }), button);
    };
    const section = (title, ...content) => card(title, el('div', { class: 'text' }, ...content));
    const paragraph = text => el('p', { textContent: text });

    // Nothing on this page changes while it is open.
    return async () => {
      if (built) return;
      const { allowModifications } = await get('/api/overview');
      // Asked from the server itself, so the list cannot differ from what a client gets.
      const response = await fetch('/mcp', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'X-Inspector': '1' },
        body: JSON.stringify({ jsonrpc: '2.0', id: 1, method: 'tools/list' })
      });
      if (!response.ok) throw new Error('HTTP ' + response.status);
      const { result } = await response.json();

      const url = location.origin + '/mcp';
      const json = server => JSON.stringify({ mcpServers: { sampsharp: { type: 'http', url, ...server } } }, null, 2);

      built = true;
      body.replaceChildren(
        section('Let an AI assistant look into this server',
          paragraph('The inspector is a Model Context Protocol (MCP) server. A connected assistant can read the entities, ' +
            'components, systems and events of the running game mode.'),
          paragraph('Add it to your client as a Streamable HTTP server with this URL:'), snippet(url),
          paragraph('Many clients take a configuration like this one. The names of the file and its keys differ per ' +
            'client, so check its documentation.'),
          snippet(json())),
        section('Allow changes',
          allowModifications
            ? [paragraph('To also let the assistant change values and destroy entities, have the client send the ' +
              'header X-Inspector with any value:'), snippet(json({ headers: { 'X-Inspector': '1' } }))]
            : paragraph('This server is read-only. Set AllowModifications in the options of the inspector to let an ' +
              'assistant change values and destroy entities.'),
          paragraph('Player names, chat messages and other values which players write reach the assistant. Keep this in ' +
            'mind before allowing changes on a server others play on.')),
        card('Tools', table(['Tool', 'Description'], result.tools.map(t => el('tr', {},
          el('td', { class: 'mono' }, t.name, t.annotations.readOnlyHint === false && el('span', { class: 'tag', textContent: 'changes' })),
          el('td', { textContent: t.description }))))));
    };
  },

  events(root) {
    const filter = el('input', { type: 'search', id: 'search', placeholder: 'Filter by name or argument  (/)' });
    const rows = el('tbody');
    const clear = el('button', { textContent: 'Clear' });
    const components = el('input', { type: 'checkbox', checked: state.componentEvents });
    root.append(el('div', { class: 'page' }, el('div', { class: 'toolbar' }, filter,
      el('label', {}, components, ' Component changes'), clear),
      el('section', { class: 'card' }, el('table', {},
        el('thead', {}, el('tr', {}, ['Time', 'Event', 'Arguments'].map(h => el('th', { textContent: h })))), rows))));
    const match = row => {
      row.hidden = (!state.componentEvents && row.dataset.component !== undefined) ||
        !row.textContent.toLowerCase().includes(filter.value.toLowerCase());
    };
    components.addEventListener('change', () => { state.componentEvents = components.checked; [...rows.children].forEach(match); });
    let last = 0;
    filter.addEventListener('input', () => [...rows.children].forEach(match));
    clear.addEventListener('click', () => rows.replaceChildren());
    return async () => {
      for (const e of await get('/api/events?after=' + last)) {
        last = e.sequence;
        const row = el('tr', {},
          el('td', { class: 'muted mono', textContent: time(e.time) }),
          el('td', { class: 'mono', textContent: e.name }),
          el('td', { class: 'mono' }, e.arguments.map((a, i) => [i ? ', ' : '', a.link ? entityLink(a.link, a.value) : a.value])));
        if (e.name.startsWith('OnComponent')) row.dataset.component = '';
        match(row);
        rows.prepend(row);
      }
      while (rows.children.length > 1000) rows.lastChild.remove();
    };
  }
};

// Refreshes which only read what the stream announces; now and then too, in case something went unannounced.
const slowRefresh = 5000;
let live = false, structure = 0, stream = null, run = null, refreshedAt = 0;

const currentPage = () => location.hash.slice(2).split(/[/?]/)[0];

const state = { paused: false, editing: false, componentEvents: true, query: '', expanded: new Set(), collapsed: new Set(), limits: new Map() };
let update = null, running = false, again = false, againManual = false;

async function refresh(manual) {
  if (running) { again = true; againManual ||= manual === true; return; }
  running = true;
  const current = update;
  try {
    await current(manual === true);
    // The server has restarted, so what the page remembers is of the previous run.
    if (status.textContent) { status.textContent = ''; route(); }
  } catch (error) {
    console.error(error);
    status.textContent = 'Server not reachable';
  } finally {
    running = false;
    if (again) { const next = againManual; again = againManual = false; refresh(next); }
  }
}

const status = document.getElementById('status');

function route() {
  const [path, query] = location.hash.slice(2).split('?');
  const [name, argument] = path.split('/');
  const page = pages[name] ? name : 'overview';
  for (const a of document.querySelectorAll('nav a')) a.classList.toggle('active', a.hash === '#/' + page);
  const root = document.getElementById('page');
  // The pages are built again on every navigation; keep the scroll position of the tree.
  const scroll = root.querySelector('.sidebar .scroll')?.scrollTop;
  state.editing = false;
  root.replaceChildren();
  update = pages[page](root, argument, new URLSearchParams(query));
  Promise.resolve(refresh(true)).then(() => {
    const list = root.querySelector('.sidebar .scroll');
    if (list && scroll) list.scrollTop = scroll;
  });
}

const pause = document.getElementById('pause');
function togglePause() {
  state.paused = !state.paused;
  pause.classList.toggle('on', state.paused);
  pause.textContent = state.paused ? 'Paused' : 'Pause';
}
pause.addEventListener('click', togglePause);
addEventListener('keydown', e => {
  if (e.target.matches('input, select, textarea') || e.ctrlKey || e.metaKey) return;
  if (e.key === '/') { e.preventDefault(); document.getElementById('search')?.focus(); }
  if (e.key === 'p') togglePause();
});
addEventListener('hashchange', route);
get('/api/overview').then(o => { modifications = o.allowModifications; }).finally(route);
setInterval(() => {
  if (state.paused || document.hidden) return;
  const page = currentPage();
  if (live && (page === 'events' || page === 'types') && Date.now() - refreshedAt < slowRefresh) return;
  refreshedAt = Date.now();
  // A failure shows when the page refreshes.
  sample().catch(() => {}).finally(() => refresh());
}, 1000);

// A browser allows only a few connections per server, so hidden tabs do not keep theirs.
function connect() {
  if (document.hidden) {
    stream?.close();
    stream = null;
    live = false;
  } else if (!stream) {
    let events = null;
    stream = new EventSource('/api/stream');
    stream.addEventListener('open', () => { live = true; });
    stream.addEventListener('error', () => { live = false; status.textContent = 'Server not reachable'; });
    stream.addEventListener('message', message => {
      const change = JSON.parse(message.data);
      // What the page remembers is of the previous run.
      const restarted = run !== null && run !== change.run;
      run = change.run;
      const added = events !== change.events, changed = structure !== change.structure;
      events = change.events;
      structure = change.structure;
      if (restarted) { watches.clear(); route(); return; }
      const page = currentPage();
      if (!state.paused && ((page === 'events' && added) || ((page === 'entities' || page === 'types') && changed))) {
        refreshedAt = Date.now();
        refresh();
      }
    });
  }
}
document.addEventListener('visibilitychange', connect);
connect();
