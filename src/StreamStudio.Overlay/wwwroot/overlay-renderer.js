(function () {
  'use strict';

  var STAGE_W = 1920;
  var STAGE_H = 1080;
  var SAFE_L = 656.25;
  var SAFE_R = 1263.75;
  var MAX_AUDIO = 16;
  // Recent chat kept for the chat box (it shows at most 30), so a long stream doesn't build up memory.
  var MAX_CHAT = 100;
  var LOGO_FILE = /^platform-[a-z0-9-]+\.svg$/;
  // Platform logos sit next to this script: /overlay/assets/ on stream, _content/StreamStudio.Overlay/ in the app.
  var ASSET_BASE = (function () {
    var script = typeof document !== 'undefined' ? document.currentScript : null;
    var src = script && script.src ? String(script.src) : '';
    var slash = src.lastIndexOf('/');
    return slash >= 0 ? src.slice(0, slash + 1) : '';
  })();

  function clamp(value, min, max) { return Math.min(max, Math.max(min, value)); }
  function pick(value, fallback) { return value === undefined || value === null ? fallback : value; }
  function nowMs(ctx) { return Date.now() + ctx.serverOffset; }
  function parseTime(value) { var t = value ? Date.parse(value) : NaN; return isNaN(t) ? null : t; }
  function color(value, fallback) { return typeof value === 'string' && value ? value : fallback; }
  function text(parent, value) { parent.textContent = value === undefined || value === null ? '' : String(value); }

  function applyBox(el, box) {
    box = box || {};
    el.style.left = pick(box.x, 0) + 'px';
    el.style.top = pick(box.y, 0) + 'px';
    el.style.width = pick(box.width, 100) + 'px';
    el.style.height = pick(box.height, 100) + 'px';
    el.style.zIndex = String(pick(box.z, 0));
    el.style.transform = 'rotate(' + pick(box.rotation, 0) + 'deg)';
  }

  function innerOf(el) {
    var inner = el.firstElementChild;
    if (!inner || !inner.classList.contains('ss-item-inner')) {
      el.textContent = '';
      inner = document.createElement('div');
      inner.className = 'ss-item-inner';
      el.appendChild(inner);
    }
    return inner;
  }

  function clearMissing(container) {
    delete container.dataset.missing;
    container.classList.remove('ss-media-missing');
    var ph = container.querySelector('.ss-missing-placeholder');
    if (ph) { ph.parentNode.removeChild(ph); }
  }

  function markMissing(ctx, outer, container, media) {
    container.dataset.missing = '1';
    if (media) { media.style.display = 'none'; }
    if (!ctx.options.showHidden) { outer.style.display = 'none'; return; }
    outer.style.display = '';
    container.classList.add('ss-media-missing');
    if (!container.querySelector('.ss-missing-placeholder')) {
      var placeholder = document.createElement('div');
      placeholder.className = 'ss-missing-placeholder';
      placeholder.textContent = 'File missing';
      container.appendChild(placeholder);
    }
  }

  function mediaLoaded(outer, container, media) {
    if (media) { media.dataset.loadSeq = ''; }
    outer.style.display = '';
    if (media) { media.style.display = ''; }
    clearMissing(container);
  }

  function scheduleMissingFallback(ctx, outer, container, media, url) {
    var seq = String(Date.now()) + Math.random();
    media.dataset.loadSeq = seq;
    window.setTimeout(function () {
      if (media.dataset.loadSeq !== seq || media.getAttribute('src') !== url) { return; }
      if (!media.complete || media.naturalWidth > 0 || media.readyState >= 2) { return; }
      markMissing(ctx, outer, container, media);
    }, 750);
  }

  function applyTextStyle(el, style) {
    style = style || {};
    el.style.fontFamily = pick(style.fontFamily, 'Segoe UI');
    el.style.fontSize = pick(style.fontSize, 48) + 'px';
    el.style.fontWeight = style.bold === false ? '500' : '800';
    el.style.color = color(style.color, '#fff');
    el.style.background = color(style.background, 'rgba(0,0,0,.55)');
    el.style.textAlign = pick(style.align, 'center');
    var outline = pick(style.outlineWidth, 0);
    if (outline > 0) {
      var oc = color(style.outlineColor, '#000');
      el.style.textShadow = '0 0 ' + outline + 'px ' + oc + ', 0 2px ' + (outline + 2) + 'px ' + oc;
    } else {
      el.style.textShadow = '0 3px 16px rgba(0,0,0,.45)';
    }
  }

  function mediaUrl(ctx, id) {
    if (!id) { return ''; }
    if (ctx.options.mediaUrl) { return ctx.options.mediaUrl(id); }
    var base = ctx.options.mediaBaseUrl || '/media/';
    var query = ctx.options.mediaQuery || '';
    return base + encodeURIComponent(id) + query;
  }

  function createLayer(ctx, name) {
    var el = document.createElement('div');
    el.className = 'ss-layer ss-' + name;
    ctx.stage.appendChild(el);
    return el;
  }

  function create(root, options) {
    options = options || {};
    root.classList.add('ss-root');
    root.textContent = '';
    var viewport = document.createElement('div');
    viewport.className = 'ss-viewport';
    var stage = document.createElement('div');
    stage.className = 'ss-stage';
    viewport.appendChild(stage);
    root.appendChild(viewport);

    var ctx = {
      root: root,
      viewport: viewport,
      stage: stage,
      options: {
        audio: !!options.audio,
        showSafeZone: !!options.showSafeZone,
        showHidden: !!options.showHidden,
        animations: options.animations !== false,
        version: options.version || '1',
        mediaUrl: options.mediaUrl,
        mediaBaseUrl: options.mediaBaseUrl,
        mediaQuery: options.mediaQuery || '',
        soundFinished: options.soundFinished,
        assetBaseUrl: typeof options.assetBaseUrl === 'string' ? options.assetBaseUrl : ASSET_BASE,
        previewScreenId: options.previewScreenId || null,
        // The editor draws one scene's texts (scene) or every text whatever its scene (allScenes); the stream follows the live scene.
        scene: typeof options.scene === 'string' && options.scene ? options.scene : null,
        allScenes: !!options.allScenes
      },
      serverOffset: 0,
      liveSince: null,
      // The scene on air and when it went on air (ms), and the social accounts the app says to show.
      scene: null,
      sceneSince: null,
      socials: [],
      // What the last drawing was for (which scene, since when), so a different one counts as a scene change.
      sceneStamp: undefined,
      sceneChanged: false,
      // When the earliest scene intro on stage ends (ms), so the stage is drawn again then; 0 for none.
      introEnds: 0,
      state: null,
      nodes: {},
      chatMessages: [],
      // The chat box's rows, oldest first: { msg, row, stamp, faded }, always the newest messages it shows.
      chatRows: [],
      chatKey: null,
      timers: [],
      screenTimer: null,
      bannerRetry: [],
      alerts: {},
      // Playing sounds by play id, oldest first. A Map, so an id from a message can't reach Object.prototype.
      audio: new Map(),
      music: null,
      musicId: null,
      timerHandle: 0,
      resizeHandle: 0,
      layers: {}
    };

    ctx.layers.safe = createLayer(ctx, 'safe-zone');
    ctx.layers.items = createLayer(ctx, 'items');
    ctx.layers.chat = createLayer(ctx, 'chat-layer');
    ctx.layers.screen = createLayer(ctx, 'screen-layer');
    ctx.layers.fx = createLayer(ctx, 'fx');

    resize(ctx);
    window.addEventListener('resize', function () { resize(ctx); });
    ctx.timerHandle = window.setInterval(function () { updateTimers(ctx); fitBanners(ctx); updateChatFade(ctx); endIntros(ctx); }, 250);
    drawSafeZone(ctx);

    return {
      handleMessage: function (message) { handleMessage(ctx, message); },
      setOptions: function (partial) {
        partial = partial || {};
        for (var k in partial) { if (Object.prototype.hasOwnProperty.call(partial, k)) { ctx.options[k] = partial[k]; } }
        window.StreamStudioOverlayAnimations = ctx.options.animations;
        drawSafeZone(ctx);
        render(ctx);
      },
      getStageTransform: function () { return getTransform(ctx); },
      destroy: function () {
        window.clearInterval(ctx.timerHandle);
        endAlert(ctx, null, false);
        stopAllAudio(ctx);
        root.textContent = '';
      }
    };
  }

  function getTransform(ctx) {
    var vw = ctx.viewport.clientWidth || 1;
    var vh = ctx.viewport.clientHeight || 1;
    var scale = Math.min(vw / STAGE_W, vh / STAGE_H);
    return { scale: scale, offsetX: (vw - STAGE_W * scale) / 2, offsetY: (vh - STAGE_H * scale) / 2 };
  }

  function resize(ctx) {
    var t = getTransform(ctx);
    ctx.stage.style.transform = 'translate(' + t.offsetX + 'px,' + t.offsetY + 'px) scale(' + t.scale + ')';
  }

  function handleMessage(ctx, message) {
    if (typeof message === 'string') { message = JSON.parse(message); }
    if (!message || !message.type) { return; }
    if (message.type === 'state') {
      ctx.state = message.state || {};
      ctx.serverOffset = parseTime(message.serverTime) === null ? 0 : parseTime(message.serverTime) - Date.now();
      ctx.liveSince = parseTime(message.liveSince);
      ctx.scene = typeof message.scene === 'string' && message.scene ? message.scene : null;
      ctx.sceneSince = parseTime(message.sceneSince);
      ctx.socials = Array.isArray(message.socialAccounts) ? message.socialAccounts : [];
      render(ctx);
    } else if (message.type === 'sound') {
      playSound(ctx, message);
    } else if (message.type === 'stopSounds') {
      stopAllAudio(ctx);
    } else if (message.type === 'celebrate') {
      celebrate(ctx, message.title || 'Goal', message.goalId);
    } else if (message.type === 'alert') {
      showAlert(ctx, message);
    } else if (message.type === 'alertEnd') {
      endAlert(ctx, typeof message.id === 'string' ? message.id : '', !!message.stopSound);
    } else if (message.type === 'chat') {
      addChat(ctx, message.message);
    } else if (message.type === 'chatDelete') {
      deleteChat(ctx, message.deletion || {});
    } else if (message.type === 'chatHistory') {
      ctx.chatMessages = keepRecent((message.messages || []).slice(0));
      renderChat(ctx);
    }
  }

  function render(ctx) {
    resize(ctx);
    drawSafeZone(ctx);
    if (!ctx.state) { return; }
    applyBrand(ctx);
    var stamp = sceneStamp(ctx);
    ctx.sceneChanged = ctx.sceneStamp !== undefined && ctx.sceneStamp !== stamp;
    ctx.sceneStamp = stamp;
    ctx.introEnds = 0;
    renderItems(ctx, ctx.state.stickers || [], 'sticker', renderSticker);
    renderItems(ctx, ctx.state.goals || [], 'goal', renderGoal);
    renderItems(ctx, ctx.state.timers || [], 'timer', renderTimer);
    renderItems(ctx, ctx.state.texts || [], 'text', renderTextItem, textShown);
    if (chatKey(ctx) !== ctx.chatKey) { renderChat(ctx); }
    renderScreen(ctx);
    updateTimers(ctx);
  }

  function applyBrand(ctx) {
    var brand = ctx.state && ctx.state.brand;
    ctx.root.classList.toggle('has-brand-kit', !!brand);
    var dark = brand && brand.dark;
    var typography = brand && brand.typography;
    var shadow = brand && brand.shadow;
    var radius = brand && brand.radius;
    var values = {};
    if (dark && typography && radius && shadow) {
      values['--ss-brand-surface'] = validHex(dark.surface) ? dark.surface : null;
      values['--ss-brand-ink'] = validHex(dark.ink) ? dark.ink : null;
      values['--ss-brand-accent'] = validHex(dark.accent) ? dark.accent : null;
      values['--ss-brand-on-accent'] = validHex(dark.onAccent) ? dark.onAccent : null;
      values['--ss-brand-secondary'] = validHex(brand.secondary) ? brand.secondary : null;
      values['--ss-brand-surface-82'] = rgba(dark.surface, .82);
      values['--ss-brand-accent-40'] = rgba(dark.accent, .40);
      values['--ss-brand-accent-70'] = rgba(dark.accent, .70);
      values['--ss-brand-accent-94'] = rgba(dark.accent, .94);
      values['--ss-brand-secondary-94'] = rgba(brand.secondary, .94);
      values['--ss-brand-heading-font'] = brandFont(typography.heading);
      values['--ss-brand-body-font'] = brandFont(typography.body);
      var panel = Number(radius.panel);
      values['--ss-brand-radius'] = Number.isFinite(panel) && panel >= 0 && panel <= 48 ? panel + 'px' : null;
      var offset = Number(shadow.offset), blur = Number(shadow.blur), opacity = Number(shadow.opacity);
      if (Number.isFinite(offset) && Number.isFinite(blur) && Number.isFinite(opacity)
        && offset >= 0 && offset <= 40 && blur >= 0 && blur <= 80 && opacity >= 0 && opacity <= 1) {
        values['--ss-brand-shadow'] = '0 ' + offset + 'px ' + blur + 'px rgb(0 0 0 / ' + opacity + ')';
      }
    }
    [
      '--ss-brand-surface', '--ss-brand-ink', '--ss-brand-accent', '--ss-brand-on-accent',
      '--ss-brand-secondary', '--ss-brand-heading-font', '--ss-brand-body-font',
      '--ss-brand-radius', '--ss-brand-shadow', '--ss-brand-surface-82',
      '--ss-brand-accent-40', '--ss-brand-accent-70', '--ss-brand-accent-94', '--ss-brand-secondary-94'
    ].forEach(function (name) {
      var value = values[name];
      if (value) ctx.root.style.setProperty(name, value);
      else ctx.root.style.removeProperty(name);
    });
  }

  function brandFont(name) {
    var fonts = {
      'Manrope': 'sans-serif',
      'DM Sans': 'sans-serif',
      'Work Sans': 'sans-serif',
      'Source Sans 3': 'sans-serif',
      'Libre Baskerville': 'serif',
      'Bitter': 'serif',
      'Fraunces': 'serif',
      'IBM Plex Mono': 'monospace'
    };
    return Object.prototype.hasOwnProperty.call(fonts, name) ? '"' + name + '", ' + fonts[name] : null;
  }

  function rgba(value, alpha) {
    if (!validHex(value)) return null;
    return 'rgba(' + parseInt(value.slice(1, 3), 16) + ',' + parseInt(value.slice(3, 5), 16) + ','
      + parseInt(value.slice(5, 7), 16) + ',' + alpha + ')';
  }

  // Which scene the stage is being drawn for. The stream follows the live scene, so the live scene going on air again
  // (a new time) counts as a scene change too, even when the page never saw it leave.
  function sceneStamp(ctx) {
    if (ctx.options.allScenes) { return '*'; }
    if (ctx.options.scene) { return 's:' + ctx.options.scene; }
    return 'l:' + (ctx.scene || '') + '|' + (ctx.sceneSince === null ? '' : ctx.sceneSince);
  }

  // The scene texts are drawn for: the one the editor picked, otherwise the live one (null when it isn't known).
  function sceneShown(ctx) { return ctx.options.scene || ctx.scene; }

  // Whether a text belongs to a scene. Without a list of scenes it belongs to every scene; with one, only to those in it.
  function shownInScene(scenes, scene) {
    if (!Array.isArray(scenes)) { return true; }
    return typeof scene === 'string' && scenes.indexOf(scene) >= 0;
  }

  // When a scene intro ends (ms, the server's clock), or null when it isn't an intro or the scene's start isn't known.
  function introEnd(seconds, since) {
    return seconds > 0 && typeof since === 'number' ? since + seconds * 1000 : null;
  }

  // The words with {scene} replaced by the scene's name.
  function withScene(value, scene) {
    var words = value === undefined || value === null ? '' : String(value);
    return words.toLowerCase().indexOf('{scene}') < 0 ? words : words.replace(/\{scene\}/gi, function () { return scene || 'Scene'; });
  }

  // The social accounts a bar shows: all the app sent, or only the ones the bar names, in the app's order.
  function socialsFor(socials, ids) {
    var shown = [];
    for (var i = 0; i < socials.length; i++) {
      var account = socials[i];
      if (!account || typeof account.label !== 'string' || !account.label) { continue; }
      if (Array.isArray(ids) && ids.indexOf(account.id) < 0) { continue; }
      shown.push(account);
    }
    return shown;
  }

  // Whether a text is on the stage right now, apart from being switched on: it belongs to the scene being drawn, its
  // scene intro is still running, and a social media bar has something to show (the editor draws it empty, with a hint).
  function textShown(ctx, item) {
    if (!ctx.options.allScenes && !shownInScene(item.scenes, sceneShown(ctx))) { return false; }
    var following = !ctx.options.showHidden && !ctx.options.allScenes && !ctx.options.scene;
    if (following && item.sceneIntroSeconds > 0) {
      var ends = introEnd(item.sceneIntroSeconds, ctx.sceneSince);
      if (ends === null || nowMs(ctx) >= ends) { return false; }
      if (!ctx.introEnds || ends < ctx.introEnds) { ctx.introEnds = ends; }
    }
    return !(item.kind === 'socials' && !ctx.options.showHidden && socialsFor(ctx.socials, item.socialIds).length === 0);
  }

  // Draws the stage again once a scene intro has run out, so its text goes without waiting for the next message.
  function endIntros(ctx) {
    if (ctx.introEnds && nowMs(ctx) >= ctx.introEnds) { render(ctx); }
  }

  function renderItems(ctx, items, kind, renderer, gate) {
    var live = {};
    for (var i = 0; i < items.length; i++) {
      var item = items[i];
      if (!item || !item.id) { continue; }
      var key = kind + ':' + item.id;
      var el = ctx.nodes[key];
      if ((!item.visible && !ctx.options.showHidden) || (gate && !gate(ctx, item))) {
        if (el) { beginExit(ctx, key, el); }
        continue;
      }
      live[key] = true;
      var entering = !el || el.classList.contains('ss-exiting');
      if (!el) {
        el = document.createElement('div');
        el.className = 'ss-item ss-' + kind;
        el.dataset.itemId = item.id;
        el.dataset.itemKind = kind;
        ctx.layers.items.appendChild(el);
        ctx.nodes[key] = el;
        innerOf(el);
      }
      el.style.display = '';
      cancelExit(el);
      el.dataset.animations = ctx.options.animations ? '1' : '0';
      el.classList.toggle('ss-hidden-ghost', !item.visible);
      // A text plays its animation when it comes onto the stage for a new scene, and again for each scene its intro starts.
      if (gate && (entering ? ctx.sceneChanged || item.sceneIntroSeconds > 0 : ctx.sceneChanged && item.sceneIntroSeconds > 0)) { el.dataset.enter = '1'; }
      renderer(ctx, el, item);
    }
    for (var nodeKey in ctx.nodes) {
      if (nodeKey.indexOf(kind + ':') === 0 && !live[nodeKey]) {
        beginExit(ctx, nodeKey, ctx.nodes[nodeKey]);
      }
    }
  }

  function beginExit(ctx, key, el) {
    if (!el || el.classList.contains('ss-exiting')) { return; }
    if (!ctx.options.animations) { removeNode(ctx, key, el); return; }
    el.classList.add('ss-exiting');
    innerOf(el).classList.add('ss-exit');
    el.ssExitTimer = window.setTimeout(function () { removeNode(ctx, key, el); }, 260);
  }

  // An item back on the stage before its exit has finished stays: its removal is called off.
  function cancelExit(el) {
    if (el.ssExitTimer) { window.clearTimeout(el.ssExitTimer); el.ssExitTimer = 0; }
    el.classList.remove('ss-exiting');
    innerOf(el).classList.remove('ss-exit');
  }

  function removeNode(ctx, key, el) {
    if (el && el.parentNode) { el.parentNode.removeChild(el); }
    if (ctx.nodes[key] === el) { delete ctx.nodes[key]; }
  }

  function animate(el, item) {
    var target = innerOf(el);
    var stamp = item.shownAt || '';
    // Set by renderItems when the text came onto the stage with its scene; it's used up by this drawing.
    var entering = el.dataset.enter === '1';
    delete el.dataset.enter;
    target.classList.remove('ss-exit');
    if (!ctxAnimationsEnabled(el) || !item.visible) { return; }
    var shown = el.dataset.shownAt !== stamp && stamp;
    if (shown || entering) {
      if (shown) { el.dataset.shownAt = stamp; }
      target.classList.remove('ss-anim-fade', 'ss-anim-pop', 'ss-anim-slide', 'ss-anim-bounce');
      if (item.animation && item.animation !== 'none') {
        void target.offsetWidth;
        target.classList.add('ss-anim-' + item.animation);
      }
    }
  }

  function ctxAnimationsEnabled(el) {
    return el.dataset.animations !== '0';
  }

  function renderSticker(ctx, el, item) {
    applyBox(el, item.box);
    el.style.opacity = pick(item.opacity, 1);
    var inner = innerOf(el);
    animate(el, item);
    var tag = item.kind === 'video' ? 'VIDEO' : 'IMG';
    var media = inner.querySelector('.ss-media');
    if (!media || media.tagName !== tag) {
      inner.textContent = '';
      media = document.createElement(tag.toLowerCase());
      media.className = 'ss-media';
      if (tag === 'VIDEO') { media.autoplay = true; media.loop = true; media.muted = true; media.playsInline = true; }
      media.onerror = function () { markMissing(ctx, el, inner, media); };
      media.onload = function () { mediaLoaded(el, inner, media); };
      media.oncanplay = function () { mediaLoaded(el, inner, media); };
      inner.appendChild(media);
    }
    var url = mediaUrl(ctx, item.mediaId);
    if (media.getAttribute('src') !== url) { clearMissing(inner); media.style.display = ''; media.setAttribute('src', url); scheduleMissingFallback(ctx, el, inner, media, url); }
    else if (inner.dataset.missing === '1') { markMissing(ctx, el, inner, media); }
  }

  function renderGoal(ctx, el, item) {
    applyBox(el, item.box);
    var inner = innerOf(el);
    var pct = item.target > 0 ? clamp(item.current / item.target, 0, 1) : 0;
    if (!inner.querySelector('.ss-goal-card')) {
      inner.textContent = '';
      var wrap = document.createElement('div');
      wrap.className = 'ss-goal-card';
      var label = document.createElement('div'); label.className = 'ss-goal-label';
      var track = document.createElement('div'); track.className = 'ss-goal-track';
      var fill = document.createElement('div'); fill.className = 'ss-goal-fill';
      var ring = document.createElementNS('http://www.w3.org/2000/svg', 'svg'); ring.setAttribute('viewBox', '0 0 100 100'); ring.classList.add('ss-goal-ring');
      var ringTrack = document.createElementNS('http://www.w3.org/2000/svg', 'circle'); ringTrack.setAttribute('class', 'ss-goal-ring-track'); ringTrack.setAttribute('cx', '50'); ringTrack.setAttribute('cy', '50'); ringTrack.setAttribute('r', '42');
      var circle = document.createElementNS('http://www.w3.org/2000/svg', 'circle'); circle.setAttribute('class', 'ss-goal-ring-fill'); circle.setAttribute('cx', '50'); circle.setAttribute('cy', '50'); circle.setAttribute('r', '42');
      ring.appendChild(ringTrack); ring.appendChild(circle);
      track.appendChild(fill); wrap.appendChild(label); wrap.appendChild(track); wrap.appendChild(ring); inner.appendChild(wrap);
    }
    var suffix = item.currency || item.unit || '';
    text(inner.querySelector('.ss-goal-label'), item.title + '  ' + item.current + ' / ' + item.target + (suffix ? ' ' + suffix : ''));
    inner.querySelector('.ss-goal-fill').style.width = (pct * 100) + '%';
    var branded = !!(ctx.state && ctx.state.brand);
    inner.querySelector('.ss-goal-fill').style.background = branded && item.color
      ? item.color
      : item.color && item.color !== '#22C55E' ? item.color : 'linear-gradient(90deg, #8B5CF6, #EC4899)';
    var ringCircle = inner.querySelector('.ss-goal-ring-fill');
    ringCircle.style.stroke = color(item.color, '#22c55e');
    ringCircle.style.strokeDasharray = (pct * 264) + ' 264';
    ringCircle.style.opacity = pct > 0 ? '1' : '0';
    el.classList.toggle('ss-goal-as-ring', item.style === 'ring');
    el.classList.toggle('ss-goal-as-text', item.style === 'text');
  }

  function renderTimer(ctx, el, item) {
    applyBox(el, item.box);
    var inner = innerOf(el);
    if (!inner.querySelector('.ss-timer-label')) {
      inner.textContent = '';
      var label = document.createElement('div'); label.className = 'ss-timer-label';
      var value = document.createElement('div'); value.className = 'ss-timer-value';
      inner.appendChild(label); inner.appendChild(value);
    }
    applyTextStyle(inner, item.style);
    // Everything the 4-times-a-second update needs, kept here so it reads no attributes and finds no elements.
    var t = timerOf(ctx, el);
    var valueEl = inner.querySelector('.ss-timer-value');
    if (t.value !== valueEl) { t.value = valueEl; t.shown = null; }
    t.inner = inner;
    t.label = inner.querySelector('.ss-timer-label');
    t.item = item;
    t.base = parseFloat(String(pick(item.style && item.style.fontSize, 48)) || '0');
    t.labelText = String(item.label || item.name || '');
    t.fitKey = null;
    t.fit = true;
    text(t.label, t.labelText);
  }

  function timerOf(ctx, el) {
    for (var i = 0; i < ctx.timers.length; i++) { if (ctx.timers[i].el === el) { return ctx.timers[i]; } }
    var t = { el: el, inner: null, label: null, value: null, item: null, base: 0, labelText: '', shown: null, next: null, fit: false, fitKey: null, width: 0, height: 0, scale: 1 };
    ctx.timers.push(t);
    return t;
  }

  // Shrinks each timer's font (never grows it) so the label and time always fit the item's box. Measures them all
  // together, so there's one layout however many timers there are.
  function fitTimers(list) {
    var todo = [];
    for (var i = 0; i < list.length; i++) {
      var t = list[i];
      if (!t.width || !t.height) { continue; }
      t.fit = false;
      var key = t.width + 'x' + t.height + '|' + t.base + '|' + t.labelText + t.shown;
      if (t.fitKey === key) { continue; }
      t.fitKey = key;
      t.inner.style.fontSize = t.base + 'px';
      todo.push(t);
    }
    for (var j = 0; j < todo.length; j++) {
      var m = todo[j];
      var cs = window.getComputedStyle(m.inner);
      var availW = m.width - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
      var availH = m.height - parseFloat(cs.paddingTop) - parseFloat(cs.paddingBottom);
      var needW = m.value.offsetWidth;
      var needH = m.label.offsetHeight + (parseFloat(window.getComputedStyle(m.label).marginBottom) || 0) + m.value.offsetHeight;
      m.scale = Math.min(1, needW > 0 ? availW / needW : 1, needH > 0 ? availH / needH : 1);
    }
    for (var k = 0; k < todo.length; k++) {
      if (todo[k].scale < 1) { todo[k].inner.style.fontSize = Math.max(10, Math.floor(todo[k].base * todo[k].scale * 0.97)) + 'px'; }
    }
  }

  function updateTimers(ctx) {
    var now = nowMs(ctx);
    var fits = null;
    for (var i = 0; i < ctx.timers.length; i++) {
      var t = ctx.timers[i];
      if (t.el.parentNode !== ctx.layers.items) { ctx.timers.splice(i--, 1); continue; }
      var item = t.item;
      var countdown = item.kind === 'countdown' || item.kind === 'countdownTo';
      var ms = displayMs(item, now, ctx.liveSince);
      var shown = String(countdown && ms <= 0 && item.endText ? item.endText : formatMs(ms, countdown));
      t.next = shown === t.shown ? null : shown;
      if (t.next !== null) { t.fit = true; }
      if (t.fit && t.base > 0) { (fits = fits || []).push(t); }
    }
    // A timer's box doesn't change with its text, so its size is read before anything is written.
    if (fits) {
      for (var j = 0; j < fits.length; j++) { fits[j].width = fits[j].inner.clientWidth; fits[j].height = fits[j].inner.clientHeight; }
    }
    for (var k = 0; k < ctx.timers.length; k++) {
      var w = ctx.timers[k];
      if (w.next !== null) { w.shown = w.next; w.value.textContent = w.next; }
    }
    if (fits) { fitTimers(fits); }
    var screen = ctx.screenTimer;
    if (screen && screen.timer) {
      var st = screen.timer;
      var clock = formatMs(displayMs(st, now, ctx.liveSince), st.kind === 'countdown' || st.kind === 'countdownTo');
      if (clock !== screen.shown) { screen.shown = clock; screen.el.textContent = clock; }
    }
  }

  function displayMs(t, now, liveSince) {
    var elapsed = pick(t.elapsedMsBeforeRun, 0);
    var runningSince = parseTime(t.runningSince);
    if (t.state === 'running' && runningSince !== null) { elapsed += Math.max(0, now - runningSince); }
    if (t.kind === 'countdown') { return Math.max(0, pick(t.durationMs, 0) + pick(t.addedMs, 0) - elapsed); }
    if (t.kind === 'countdownTo') { var target = parseTime(t.targetTime); return target === null ? 0 : Math.max(0, target - now); }
    if (t.kind === 'streamUptime') { return liveSince === null ? 0 : Math.max(0, now - liveSince); }
    return Math.max(0, elapsed);
  }

  function formatMs(ms, roundUp) {
    var total = roundUp ? Math.ceil(ms / 1000) : Math.floor(ms / 1000);
    var s = total % 60;
    var m = Math.floor(total / 60) % 60;
    var h = Math.floor(total / 3600);
    function pad(n) { return n < 10 ? '0' + n : String(n); }
    return h > 0 ? h + ':' + pad(m) + ':' + pad(s) : pad(m) + ':' + pad(s);
  }

  function renderTextItem(ctx, el, item) {
    applyBox(el, item.box);
    var socials = item.kind === 'socials';
    var scrolling = socials && item.socialLayout !== 'static';
    el.classList.toggle('ss-lower-third', item.kind === 'lowerThird');
    el.classList.toggle('ss-banner', item.kind === 'banner');
    el.classList.toggle('ss-ticker', item.kind === 'ticker');
    el.classList.toggle('ss-socials', socials);
    el.classList.toggle('ss-socials-scroll', scrolling);
    el.classList.toggle('ss-socials-static', socials && !scrolling);
    el.style.setProperty('--ss-accent', item.style && validHex(item.style.color) && item.style.color !== '#FFFFFF' ? item.style.color : '#8B5CF6');
    var inner = innerOf(el);
    applyTextStyle(inner, item.style);
    animate(el, item);
    var scene = sceneShown(ctx);
    if (item.kind === 'lowerThird') {
      if (!inner.querySelector('small')) { inner.textContent = ''; inner.appendChild(document.createElement('div')); inner.appendChild(document.createElement('small')); }
      text(inner.childNodes[0], withScene(item.text, scene)); text(inner.childNodes[1], withScene(item.subtitle, scene));
    } else if (socials) {
      renderSocials(ctx, el, inner, item, scrolling);
    } else if (item.kind === 'ticker') {
      if (!inner.querySelector('.ss-ticker-text')) { inner.textContent = ''; var span = document.createElement('span'); span.className = 'ss-ticker-text'; inner.appendChild(span); }
      text(inner.firstChild, withScene(item.text, scene));
      inner.firstChild.style.animationDuration = Math.max(6, (inner.firstChild.offsetWidth + pick(item.box && item.box.width, 600)) / Math.max(20, pick(item.tickerSpeed, 120))) + 's';
    } else {
      if (!inner.querySelector('.ss-banner-text')) { inner.textContent = ''; var banner = document.createElement('div'); banner.className = 'ss-banner-text'; inner.appendChild(banner); }
      text(inner.firstChild, withScene(item.text, scene));
      inner.dataset.baseFont = String(pick(item.style && item.style.fontSize, 48));
      delete inner.dataset.fitKey;
      if (!fitBanner(inner) && item.kind === 'banner' && ctx.bannerRetry.indexOf(el) < 0) { ctx.bannerRetry.push(el); }
    }
  }

  // A bar of social media accounts: each one's logo (its name for a network without a logo) and handle, scrolling past one
  // after the other or standing side by side. Its accounts are only drawn again when what it shows changes, so the scroll
  // isn't restarted by every other change on the stage.
  function renderSocials(ctx, el, inner, item, scrolling) {
    var accounts = socialsFor(ctx.socials, item.socialIds);
    var strip = inner.querySelector('.ss-socials-strip');
    if (!strip) {
      inner.textContent = '';
      strip = document.createElement('span');
      strip.className = 'ss-socials-strip';
      inner.appendChild(strip);
    }
    var handles = item.showHandles !== false;
    var colored = item.coloredIcons !== false;
    var empty = accounts.length === 0;
    var key = JSON.stringify([accounts, handles, colored, empty, ctx.options.assetBaseUrl]);
    var built = strip.dataset.key !== key;
    if (built) {
      strip.dataset.key = key;
      strip.textContent = '';
      strip.classList.toggle('ss-socials-strip-empty', empty);
      if (empty) {
        var hint = document.createElement('span');
        hint.className = 'ss-socials-empty';
        text(hint, 'Your social media shows here');
        strip.appendChild(hint);
      }
      for (var i = 0; i < accounts.length; i++) { strip.appendChild(socialEntry(accounts[i], handles, colored, ctx.options.assetBaseUrl)); }
    }
    if (scrolling) {
      // Its length is the box plus the accounts (it starts just outside the box), so every account takes the same time to cross it.
      var speed = Math.max(20, pick(item.tickerSpeed, 90));
      var motion = pick(item.box && item.box.width, 600) + '|' + pick(item.style && item.style.fontSize, 40) + '|' + speed;
      if ((built || strip.dataset.motion !== motion) && strip.offsetWidth > 0) {
        strip.dataset.motion = motion;
        strip.style.animationDuration = Math.max(6, strip.offsetWidth / speed) + 's';
      }
    } else {
      inner.dataset.baseFont = String(pick(item.style && item.style.fontSize, 40));
      delete inner.dataset.fitKey;
      if (!fitBanner(inner) && ctx.bannerRetry.indexOf(el) < 0) { ctx.bannerRetry.push(el); }
    }
  }

  // One account in a social media bar: its logo, or its name where there's no logo to show, then its handle.
  function socialEntry(account, handles, colored, assetBase) {
    var entry = document.createElement('span');
    entry.className = colored ? 'ss-social' : 'ss-social ss-social-mono';
    entry.dataset.network = typeof account.network === 'string' && /^[a-z0-9-]+$/.test(account.network) ? account.network : '';
    var name = typeof account.name === 'string' && account.name ? account.name : String(account.network || '');
    var badge = document.createElement('span');
    badge.className = 'ss-social-badge';
    text(badge, name);
    if (colored && validHex(account.color)) { badge.style.background = account.color; badge.style.color = readableOn(account.color); }
    var mark = badge;
    if (typeof account.icon === 'string' && LOGO_FILE.test(account.icon)) {
      var logo = document.createElement('img');
      logo.className = 'ss-social-icon';
      logo.alt = name;
      logo.onerror = function () { if (this.parentNode) { this.parentNode.replaceChild(badge, this); } };
      logo.src = (assetBase || '') + account.icon;
      mark = logo;
    }
    entry.appendChild(mark);
    if (handles) {
      var label = document.createElement('span');
      label.className = 'ss-social-label';
      text(label, account.label);
      entry.appendChild(label);
    }
    return entry;
  }

  // Dark words on a light colour and white on a dark one, for the name badge of a network without a logo.
  function readableOn(hex) {
    var luma = (parseInt(hex.slice(1, 3), 16) * 299 + parseInt(hex.slice(3, 5), 16) * 587 + parseInt(hex.slice(5, 7), 16) * 114) / 1000;
    return luma > 150 ? '#111' : '#fff';
  }

  // Shrinks a banner's font (never grows it, and never below half size) so its line fits the box; longer text gets an ellipsis.
  // False when it can't be measured yet (not laid out), so it's tried again. A standing social media bar fits the same way.
  function fitBanner(inner) {
    var line = inner.querySelector('.ss-banner-text') || inner.querySelector('.ss-socials-strip');
    var base = parseFloat(inner.dataset.baseFont || '0');
    if (!line || !(base > 0)) { return true; }
    var width = inner.clientWidth, height = inner.clientHeight;
    if (!width || !height) { return false; }
    var key = width + 'x' + height + '|' + base + '|' + line.textContent;
    if (inner.dataset.fitKey === key) { return true; }
    inner.dataset.fitKey = key;
    inner.style.fontSize = base + 'px';
    var cs = window.getComputedStyle(inner);
    var availW = width - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
    var availH = height - parseFloat(cs.paddingTop) - parseFloat(cs.paddingBottom);
    var scale = Math.min(1, line.scrollWidth > 0 ? availW / line.scrollWidth : 1, line.offsetHeight > 0 ? availH / line.offsetHeight : 1);
    if (scale < 1) { inner.style.fontSize = Math.max(Math.ceil(base / 2), Math.floor(base * scale * 0.97)) + 'px'; }
    return true;
  }

  // A banner's box, words and size only change when it's drawn, which fits it; only ones not laid out then wait here.
  function fitBanners(ctx) {
    for (var i = ctx.bannerRetry.length - 1; i >= 0; i--) {
      var el = ctx.bannerRetry[i];
      if (el.parentNode !== ctx.layers.items || !(el.classList.contains('ss-banner') || el.classList.contains('ss-socials-static')) || fitBanner(innerOf(el))) { ctx.bannerRetry.splice(i, 1); }
    }
  }

  function chatOf(ctx) { return ctx.state && ctx.state.chat ? ctx.state.chat : {}; }

  // Everything the chat box is drawn from apart from its messages: the rows are only drawn again when this changes.
  function chatKey(ctx) { return JSON.stringify(chatOf(ctx)) + '|' + ctx.options.assetBaseUrl; }

  // Where the chat box's rows start in ctx.chatMessages: the newest maxMessages, rounded the way slice() rounds.
  function chatStart(ctx, chat) {
    var count = ctx.chatMessages.length;
    var start = Math.max(0, count - pick(chat.maxMessages, 12));
    return start >= 0 ? Math.min(count, Math.floor(start)) : 0;
  }

  function renderChat(ctx) {
    var chat = chatOf(ctx);
    var layer = ctx.layers.chat;
    ctx.chatKey = chatKey(ctx);
    ctx.chatRows = [];
    layer.textContent = '';
    if (!chat.enabled || !chat.visible) { return; }
    applyBox(layer, chat.box);
    layer.style.fontFamily = pick(chat.fontFamily, 'var(--ss-brand-body-font, "Segoe UI", sans-serif)');
    layer.style.fontSize = pick(chat.fontSize, 26) + 'px';
    layer.style.background = color(chat.background, 'rgba(0,0,0,.35)');
    for (var i = chatStart(ctx, chat); i < ctx.chatMessages.length; i++) {
      var entry = renderChatMessage(ctx, ctx.chatMessages[i], chat);
      layer.appendChild(entry.row);
      ctx.chatRows.push(entry);
    }
  }

  function renderChatMessage(ctx, msg, chat) {
    var row = document.createElement('div'); row.className = 'ss-chat-message'; row.dataset.messageId = msg.id || '';
    var platform = platformInfo(msg, ctx.options.assetBaseUrl);
    row.dataset.platform = platform.slug;
    if (chat.showPlatformLogos !== false) { row.appendChild(platformMark(platform)); }
    var name = document.createElement('span'); name.className = 'ss-chat-name'; name.style.color = validHex(msg.color) ? msg.color : palette(msg.userLogin || msg.displayName || 'viewer'); text(name, msg.displayName || msg.userLogin || 'viewer');
    if (chat.showBadges !== false) {
      var badges = msg.badges || [];
      for (var b = 0; b < badges.length; b++) { var info = badgeInfo(badges[b]); if (!info) { continue; } var badge = document.createElement('span'); badge.className = 'ss-chat-badge ss-chat-badge-' + info.kind; text(badge, info.label); row.appendChild(badge); }
    }
    row.appendChild(name);
    var body = document.createElement('span'); body.className = msg.isAction ? 'ss-chat-body ss-chat-action' : 'ss-chat-body';
    var parts = msg.fragments || [{ text: msg.plainText || '' }];
    for (var i = 0; i < parts.length; i++) {
      var emote = emoteUrl(parts[i].emoteUrl);
      if (emote) { var img = document.createElement('img'); img.className = 'ss-chat-emote'; img.onerror = function () { this.style.display = 'none'; }; img.src = emote; img.alt = parts[i].text || ''; body.appendChild(img); }
      else { body.appendChild(document.createTextNode(parts[i].text || '')); }
    }
    row.appendChild(body);
    var stamp = parseTime(msg.timestamp) || Date.now();
    row.dataset.timestamp = String(stamp);
    // Already old enough to fade (updateChatFade's rule): it comes in faded instead of flashing up first.
    var faded = !!chat.fadeAfterSeconds && stamp < Date.now() - chat.fadeAfterSeconds * 1000;
    if (faded) { row.classList.add('ss-chat-faded'); }
    return { msg: msg, row: row, stamp: stamp, faded: faded };
  }

  // An emote's picture, only from the chat platforms' own picture servers: the ones the overlay page's content rules
  // allow (ChatPlatforms.PictureHosts). Anything else is null, and the emote shows as its words.
  function emoteUrl(value) {
    return typeof value === 'string' && value.indexOf('https://static-cdn.jtvnw.net/') === 0 ? value : null;
  }

  // Which platform a message came from: its name (the logo's label) and its logo, when it has one we serve.
  // Messages from before platforms existed are Twitch's.
  function platformInfo(msg, assetBase) {
    var slug = msg && typeof msg.platform === 'string' && /^[a-z0-9-]+$/.test(msg.platform) ? msg.platform : 'twitch';
    var name = msg && typeof msg.platformName === 'string' && msg.platformName ? msg.platformName : (slug === 'twitch' ? 'Twitch' : slug);
    var logo = msg && typeof msg.platformLogo === 'string' && LOGO_FILE.test(msg.platformLogo) ? msg.platformLogo : null;
    return { slug: slug, name: name, logoUrl: logo ? (assetBase || '') + logo : null };
  }

  function platformMark(platform) {
    var label = document.createElement('span'); label.className = 'ss-chat-platform-text'; text(label, platform.name);
    if (!platform.logoUrl) { return label; }
    var logo = document.createElement('img'); logo.className = 'ss-chat-platform'; logo.alt = platform.name; logo.title = platform.name;
    logo.onerror = function () { if (this.parentNode) { this.parentNode.replaceChild(label, this); } };
    logo.src = platform.logoUrl;
    return logo;
  }

  // A removal only ever applies to messages from its own platform: message ids and names are only unique there.
  function removesChat(del, msg) {
    if (!del || !msg) { return false; }
    if ((msg.platform || 'twitch') !== (del.platform || 'twitch')) { return false; }
    if (del.all) { return true; }
    if (del.messageId) { return msg.id === del.messageId; }
    if (del.userLogin) { return String(msg.userLogin || '').toLowerCase() === String(del.userLogin).toLowerCase(); }
    return false;
  }

  function keepRecent(messages) { return messages.length > MAX_CHAT ? messages.slice(messages.length - MAX_CHAT) : messages; }

  // The rows always show the newest messages renderChat would show, so a new message only adds its own row and the
  // rows that no longer fit go from the top.
  function addChat(ctx, msg) {
    if (!msg) { return; }
    ctx.chatMessages.push(msg);
    while (ctx.chatMessages.length > MAX_CHAT) { ctx.chatMessages.shift(); }
    var chat = chatOf(ctx);
    if (!chat.enabled || !chat.visible) { return; }
    var shown = ctx.chatMessages.length - chatStart(ctx, chat);
    if (shown > 0) {
      var entry = renderChatMessage(ctx, msg, chat);
      ctx.layers.chat.appendChild(entry.row);
      ctx.chatRows.push(entry);
    }
    trimChat(ctx, shown);
  }

  // Only the removed messages' rows go; older messages that fit again come back in above the rest.
  function deleteChat(ctx, del) {
    var count = ctx.chatMessages.length;
    ctx.chatMessages = ctx.chatMessages.filter(function (m) { return !removesChat(del, m); });
    var chat = chatOf(ctx);
    if (ctx.chatMessages.length === count || !chat.enabled || !chat.visible) { return; }
    var layer = ctx.layers.chat;
    var kept = [];
    for (var i = 0; i < ctx.chatRows.length; i++) {
      var entry = ctx.chatRows[i];
      if (removesChat(del, entry.msg)) { layer.removeChild(entry.row); } else { kept.push(entry); }
    }
    var start = chatStart(ctx, chat);
    var before = kept.length ? kept[0].row : null;
    var back = [];
    for (var j = start; j < ctx.chatMessages.length - kept.length; j++) {
      var older = renderChatMessage(ctx, ctx.chatMessages[j], chat);
      layer.insertBefore(older.row, before);
      back.push(older);
    }
    ctx.chatRows = back.concat(kept);
    trimChat(ctx, ctx.chatMessages.length - start);
  }

  function trimChat(ctx, shown) {
    while (ctx.chatRows.length > Math.max(0, shown)) { ctx.layers.chat.removeChild(ctx.chatRows.shift().row); }
  }

  function updateChatFade(ctx) {
    var chat = ctx.state && ctx.state.chat ? ctx.state.chat : null;
    if (!chat || !chat.fadeAfterSeconds) { return; }
    var cutoff = Date.now() - chat.fadeAfterSeconds * 1000;
    for (var i = 0; i < ctx.chatRows.length; i++) {
      var entry = ctx.chatRows[i];
      var faded = entry.stamp < cutoff;
      if (entry.faded !== faded) { entry.faded = faded; entry.row.classList.toggle('ss-chat-faded', faded); }
    }
  }

  function renderScreen(ctx) {
    var layer = ctx.layers.screen;
    var activeId = ctx.options.previewScreenId || (ctx.state ? ctx.state.activeScreenId : null);
    var active = ctx.state ? findById(ctx.state.screens || [], activeId) : null;
    if (!active) { layer.textContent = ''; layer.style.background = 'transparent'; ctx.screenTimer = null; stopMusic(ctx); return; }
    if (!layer.firstChild) {
      var card = document.createElement('div'); card.className = 'ss-screen-card';
      var title = document.createElement('div'); title.className = 'ss-screen-title';
      var sub = document.createElement('div'); sub.className = 'ss-screen-subtitle';
      var timer = document.createElement('div'); timer.className = 'ss-screen-timer';
      card.appendChild(title); card.appendChild(sub); card.appendChild(timer); layer.appendChild(card);
    }
    var bg = active.background || {};
    layer.style.background = bg.kind === 'media' && bg.mediaId ? 'transparent' : (bg.kind === 'color' ? color(bg.color1, '#111827') : 'linear-gradient(135deg,' + color(bg.color1, '#1e1b4b') + ',' + color(bg.color2, '#7c3aed') + ')');
    var media = layer.querySelector('.ss-screen-media');
    if (bg.kind === 'media' && bg.mediaId) {
      if (!media) { media = document.createElement('img'); media.className = 'ss-screen-media'; media.onerror = function () { markScreenMissing(ctx, layer, media); }; media.onload = function () { screenMediaLoaded(layer, media); }; layer.insertBefore(media, layer.firstChild); }
      if (media.getAttribute('src') !== mediaUrl(ctx, bg.mediaId)) { media.style.display = ''; clearScreenMissing(layer); media.src = mediaUrl(ctx, bg.mediaId); }
    } else if (media) { media.parentNode.removeChild(media); }
    applyTextStyle(layer.querySelector('.ss-screen-title'), active.titleStyle);
    text(layer.querySelector('.ss-screen-title'), active.title || ''); text(layer.querySelector('.ss-screen-subtitle'), active.subtitle || '');
    var timerEl = layer.querySelector('.ss-screen-timer');
    if (active.timerId) { timerEl.setAttribute('data-screen-timer', active.timerId); timerEl.style.display = ''; } else { timerEl.removeAttribute('data-screen-timer'); timerEl.style.display = 'none'; }
    // The timer it shows is looked up here, when the state changes, instead of on every tick.
    var shown = ctx.screenTimer && ctx.screenTimer.el === timerEl ? ctx.screenTimer.shown : null;
    ctx.screenTimer = active.timerId ? { el: timerEl, timer: findById(ctx.state.timers || [], String(active.timerId)), shown: shown } : null;
    playMusic(ctx, active);
  }

  function markScreenMissing(ctx, layer, media) {
    layer.dataset.missing = '1';
    if (media) { media.style.display = 'none'; }
    if (!ctx.options.showHidden) { return; }
    layer.classList.add('ss-media-missing');
    if (!layer.querySelector('.ss-missing-placeholder')) {
      var placeholder = document.createElement('div');
      placeholder.className = 'ss-missing-placeholder';
      placeholder.textContent = 'File missing';
      layer.appendChild(placeholder);
    }
  }

  function clearScreenMissing(layer) {
    delete layer.dataset.missing;
    layer.classList.remove('ss-media-missing');
    var ph = layer.querySelector('.ss-missing-placeholder');
    if (ph) { ph.parentNode.removeChild(ph); }
  }

  function screenMediaLoaded(layer, media) {
    if (media) { media.style.display = ''; }
    clearScreenMissing(layer);
  }

  function findById(items, id) { for (var i = 0; i < items.length; i++) { if (items[i].id === id) { return items[i]; } } return null; }
  function badgeInfo(value) {
    var v = String(value || '').toLowerCase();
    if (v === 'broadcaster') { return { kind: 'streamer', label: 'STREAMER' }; }
    if (v === 'moderator') { return { kind: 'mod', label: 'MOD' }; }
    if (v === 'vip') { return { kind: 'vip', label: 'VIP' }; }
    if (v === 'subscriber' || v === 'founder') { return { kind: 'sub', label: 'SUB' }; }
    return null;
  }

  function validHex(value) { return /^#[0-9a-fA-F]{6}$/.test(value || ''); }
  function palette(seed) { var colors = ['#f472b6', '#60a5fa', '#34d399', '#fbbf24', '#a78bfa']; var sum = 0; for (var i = 0; i < seed.length; i++) { sum += seed.charCodeAt(i); } return colors[sum % colors.length]; }

  function drawSafeZone(ctx) {
    var layer = ctx.layers.safe;
    layer.textContent = '';
    if (!ctx.options.showSafeZone) { return; }
    var left = document.createElement('div'); left.className = 'ss-safe-dim'; left.style.left = '0'; left.style.width = SAFE_L + 'px';
    var right = document.createElement('div'); right.className = 'ss-safe-dim'; right.style.left = SAFE_R + 'px'; right.style.width = (STAGE_W - SAFE_R) + 'px';
    var outline = document.createElement('div'); outline.className = 'ss-safe-outline'; outline.style.left = SAFE_L + 'px'; outline.style.width = (SAFE_R - SAFE_L) + 'px';
    var label = document.createElement('div'); label.className = 'ss-safe-label'; label.style.left = (SAFE_L + 90) + 'px'; label.style.width = (SAFE_R - SAFE_L - 180) + 'px'; text(label, 'TikTok vertical crop area');
    layer.appendChild(left); layer.appendChild(right); layer.appendChild(outline); layer.appendChild(label);
  }

  function playSound(ctx, msg) {
    if (!ctx.options.audio || !msg.mediaId) {
      if (msg.confirm && typeof ctx.options.soundFinished === 'function') { ctx.options.soundFinished(msg.playId, false); }
      return;
    }
    if (ctx.audio.size >= MAX_AUDIO) { stopAudio(ctx, ctx.audio.keys().next().value); }
    var id = String(msg.playId || Date.now()), completed = false;
    var entry = { handle: null, stop: stop };
    function stop() {
      if (entry.handle) {
        try {
          if (entry.handle.stop) { entry.handle.stop(true); }
          else { entry.handle.pause(); entry.handle.currentTime = 0; }
        } catch (e) { }
      }
      finished(false);
    }
    function finished(ok) {
      if (completed || ctx.audio.get(id) !== entry) { return; }
      ctx.audio.delete(id);
      completed = true;
      if (msg.confirm && typeof ctx.options.soundFinished === 'function') { ctx.options.soundFinished(id, ok); }
    }
    if (ctx.audio.has(id)) { stopAudio(ctx, id); }
    ctx.audio.set(id, entry);
    try {
      var sound = window.StreamStudioSound;
      if (sound) {
        var playback = sound.play(mediaUrl(ctx, msg.mediaId), msg.volume, msg.trim, function () { finished(true); }, function () { finished(false); });
        if (ctx.audio.get(id) === entry) {
          entry.handle = playback;
          if (!playback) { finished(false); }
        }
      } else {
        var audio = new Audio(mediaUrl(ctx, msg.mediaId));
        entry.handle = audio;
        audio.volume = clamp(pick(msg.volume, 1), 0, 1);
        audio.onended = function () { finished(true); };
        audio.onerror = function () { finished(false); };
        var p = audio.play();
        if (p && p.catch) { p.catch(function () { finished(false); }); }
      }
    } catch (e) {
      stop();
    }
  }
  function stopAudio(ctx, id) { var a = ctx.audio.get(id); if (a) { a.stop(); } }
  function stopAllAudio(ctx) { var keys = Array.from(ctx.audio.keys()); for (var i = 0; i < keys.length; i++) { stopAudio(ctx, keys[i]); } stopMusic(ctx); }
  function playMusic(ctx, screen) {
    if (!ctx.options.audio || !screen.musicMediaId) { stopMusic(ctx); return; }
    if (ctx.musicId === screen.musicMediaId && ctx.music) { ctx.music.volume = clamp(pick(screen.musicVolume, .4), 0, 1); return; }
    stopMusic(ctx);
    try { ctx.music = new Audio(mediaUrl(ctx, screen.musicMediaId)); ctx.music.loop = true; ctx.music.volume = clamp(pick(screen.musicVolume, .4), 0, 1); ctx.musicId = screen.musicMediaId; var p = ctx.music.play(); if (p && p.catch) { p.catch(function () { }); } } catch (e) { }
  }
  function stopMusic(ctx) { if (ctx.music) { try { ctx.music.pause(); } catch (e) { } } ctx.music = null; ctx.musicId = null; }

  function celebrate(ctx, title, goalId) {
    var banner = document.createElement('div'); banner.className = 'ss-celebration'; text(banner, '🎉 ' + title + ' reached!'); ctx.layers.fx.appendChild(banner);
    var goal = goalId ? ctx.nodes['goal:' + goalId] : null;
    if (goal) {
      var box = goal.getBoundingClientRect();
      var stage = ctx.stage.getBoundingClientRect();
      var scale = stage.width / STAGE_W || 1;
      var left = (box.left - stage.left) / scale;
      var top = (box.bottom - stage.top) / scale + 18;
      var width = box.width / scale;
      banner.style.left = left + 'px';
      banner.style.top = top + 'px';
      banner.style.width = width + 'px';
      goal.classList.add('ss-goal-pulse');
    }
    var canvas = document.createElement('canvas'); canvas.className = 'ss-confetti'; canvas.width = STAGE_W; canvas.height = STAGE_H; ctx.layers.fx.appendChild(canvas);
    var g = canvas.getContext('2d'); var pieces = [];
    for (var i = 0; i < 80; i++) { pieces.push({ x: SAFE_L + Math.random() * (SAFE_R - SAFE_L), y: 80 + Math.random() * 120, vx: -4 + Math.random() * 8, vy: Math.random() * 7, c: palette(String(i)), r: 4 + Math.random() * 7 }); }
    var start = Date.now();
    function frame() {
      var age = Date.now() - start;
      g.clearRect(0, 0, STAGE_W, STAGE_H);
      for (var j = 0; j < pieces.length; j++) { var p = pieces[j]; p.x += p.vx; p.y += p.vy; p.vy += .18; g.fillStyle = p.c; g.fillRect(p.x, p.y, p.r, p.r); }
      if (age < 2600) { window.requestAnimationFrame(frame); } else { if (canvas.parentNode) { canvas.parentNode.removeChild(canvas); } if (banner.parentNode) { banner.parentNode.removeChild(banner); } if (goal) { goal.classList.remove('ss-goal-pulse'); } }
    }
    frame();
  }

  // Alerts (0.12.0). The app has already filled in and checked the words; this only draws them, as text, never as HTML.
  var ALERT_ID = /^[A-Za-z0-9_-]{1,64}$/;
  var ALERT_MEDIA = /^[A-Za-z0-9_-]{1,80}\.[a-z0-9]{2,5}$/;
  var ALERT_TEXT_MAX = 220;
  var ALERT_MESSAGE_MAX = 200;

  function cut(value, max) {
    var s = typeof value === 'string' ? value : '';
    return s.length > max ? s.slice(0, max - 1) + '…' : s;
  }

  function finite(value, fallback) { return typeof value === 'number' && isFinite(value) ? value : fallback; }

  // What an alert message asks to draw, checked: a known id, plain words cut to size, a media file name or nothing,
  // a box kept on the stage, and a time between 1 and 60 seconds. Null when it can't be drawn.
  function alertView(msg) {
    if (!msg || typeof msg.id !== 'string' || !ALERT_ID.test(msg.id)) { return null; }
    var box = msg.box || {};
    var width = clamp(finite(box.width, 600), 40, STAGE_W);
    var height = clamp(finite(box.height, 230), 40, STAGE_H);
    var media = typeof msg.mediaId === 'string' && ALERT_MEDIA.test(msg.mediaId) ? msg.mediaId : null;
    return {
      id: msg.id,
      kind: typeof msg.kind === 'string' && /^[a-zA-Z]{1,30}$/.test(msg.kind) ? msg.kind : 'alert',
      text: cut(msg.text, ALERT_TEXT_MAX),
      message: cut(msg.message, ALERT_MESSAGE_MAX) || null,
      mediaId: media,
      mediaKind: media && msg.mediaKind === 'video' ? 'video' : (media ? 'image' : null),
      box: { x: clamp(finite(box.x, 0), 0, STAGE_W - width), y: clamp(finite(box.y, 0), 0, STAGE_H - height), width: width, height: height },
      durationMs: alertDuration(msg.durationMs)
    };
  }

  // Between 1 and 60 seconds (6 when not given). Written as comparisons so the timer it sets is plainly bounded.
  function alertDuration(value) {
    var ms = finite(value, 6000);
    return ms < 1000 ? 1000 : (ms > 60000 ? 60000 : ms);
  }

  function showAlert(ctx, msg) {
    var view = alertView(msg);
    if (!view) { return; }
    // One alert at a time: anything still up (its end message was lost) makes way.
    endAlert(ctx, null, false);
    var el = document.createElement('div');
    el.className = 'ss-alert ss-alert-' + view.kind;
    el.dataset.alertId = view.id;
    el.style.left = view.box.x + 'px';
    el.style.top = view.box.y + 'px';
    el.style.width = view.box.width + 'px';
    el.style.height = view.box.height + 'px';
    var card = document.createElement('div');
    card.className = ctx.options.animations ? 'ss-alert-card ss-alert-in' : 'ss-alert-card';
    if (view.mediaId) {
      var media = document.createElement(view.mediaKind === 'video' ? 'video' : 'img');
      media.className = 'ss-alert-media';
      if (view.mediaKind === 'video') { media.autoplay = true; media.loop = true; media.muted = true; media.playsInline = true; }
      media.onerror = function () { if (media.parentNode) { media.parentNode.removeChild(media); } };
      media.setAttribute('src', mediaUrl(ctx, view.mediaId));
      card.appendChild(media);
    }
    var line = document.createElement('div');
    line.className = 'ss-alert-text';
    text(line, view.text);
    card.appendChild(line);
    if (view.message) {
      var words = document.createElement('div');
      words.className = 'ss-alert-message';
      text(words, view.message);
      card.appendChild(words);
    }
    el.appendChild(card);
    ctx.layers.fx.appendChild(el);
    // If the end message never comes (the app closed), it goes by itself a little after its time.
    var timer = window.setTimeout(function () { endAlert(ctx, view.id, false); }, view.durationMs + 2000);
    ctx.alerts[view.id] = { el: el, timer: timer };
  }

  // Takes an alert off (all of them when id is null). Skipped: its sound stops too.
  function endAlert(ctx, id, stopSound) {
    var ids = Object.keys(ctx.alerts);
    for (var i = 0; i < ids.length; i++) {
      if (id && ids[i] !== id) { continue; }
      var shown = ctx.alerts[ids[i]];
      delete ctx.alerts[ids[i]];
      window.clearTimeout(shown.timer);
      removeAlertNode(ctx, shown.el);
    }
    if (stopSound && id) { stopAudio(ctx, id); }
  }

  function removeAlertNode(ctx, el) {
    if (!el || !el.parentNode) { return; }
    if (!ctx.options.animations) { el.parentNode.removeChild(el); return; }
    el.classList.add('ss-exit');
    window.setTimeout(function () { if (el.parentNode) { el.parentNode.removeChild(el); } }, 260);
  }

  window.StreamStudioOverlay = {
    version: '1.0.0',
    create: create,
    // Pure chat helpers, for the page-script tests.
    chat: { platformInfo: platformInfo, emoteUrl: emoteUrl, removesChat: removesChat, keepRecent: keepRecent, badgeInfo: badgeInfo, maxMessages: MAX_CHAT },
    // Pure alert helper, for the page-script tests.
    alerts: { view: alertView, textMax: ALERT_TEXT_MAX, messageMax: ALERT_MESSAGE_MAX },
    // Pure scene and social media helpers, for the page-script tests.
    scenes: { shownInScene: shownInScene, introEnd: introEnd, withScene: withScene, socialsFor: socialsFor, readableOn: readableOn }
  };
})();
