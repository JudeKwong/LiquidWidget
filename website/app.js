(() => {
  'use strict';

  // 托管在 Cloudflare 时，短横线域名统一跳到正式域名（真正的 301 由 Cloudflare Redirect Rule 负责）。
  if (location.hostname.toLowerCase().startsWith('liquid-widget.')) {
    const target = 'https://liquidwidget.' + location.hostname.slice('liquid-widget.'.length);
    location.replace(target + location.pathname + location.search + location.hash);
    return;
  }

  const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  const glass = window.QyinGlass;

  /* ── 背景：同一张 canvas 既做页面背景，也做玻璃的折射源 ── */

  const bg = document.getElementById('bg');
  const ctx = bg.getContext('2d', { alpha: false });
  const blobs = [
    { x: 0.18, y: 0.12, r: 0.55, c: [96, 142, 255], a: 0.42, sx: 0.00013, sy: 0.00009, p: 0.0 },
    { x: 0.86, y: 0.06, r: 0.46, c: [176, 108, 255], a: 0.34, sx: 0.00009, sy: 0.00013, p: 2.1 },
    { x: 0.62, y: 0.72, r: 0.55, c: [64, 208, 220], a: 0.22, sx: 0.00011, sy: 0.00007, p: 4.2 },
    { x: 0.28, y: 0.88, r: 0.4, c: [255, 138, 188], a: 0.16, sx: 0.00007, sy: 0.00011, p: 1.2 },
  ];

  let W = 0;
  let H = 0;
  let frame = 0;

  function resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    W = window.innerWidth;
    H = window.innerHeight;
    bg.width = Math.round(W * dpr);
    bg.height = Math.round(H * dpr);
    bg.style.width = W + 'px';
    bg.style.height = H + 'px';
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function paintBackground(time) {
    const t = time || 0;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.scale(bg.width / W, bg.height / H);

    const base = ctx.createLinearGradient(0, 0, W * 0.2, H);
    base.addColorStop(0, '#080d16');
    base.addColorStop(0.5, '#0a1120');
    base.addColorStop(1, '#05070d');
    ctx.fillStyle = base;
    ctx.fillRect(0, 0, W, H);

    const span = Math.max(W, H);
    for (const blob of blobs) {
      const cx = W * (blob.x + Math.sin(t * blob.sx + blob.p) * 0.06);
      const cy = H * (blob.y + Math.cos(t * blob.sy + blob.p) * 0.05);
      const radius = span * blob.r;
      const gradient = ctx.createRadialGradient(cx, cy, 0, cx, cy, radius);
      const [r, g, b] = blob.c;
      gradient.addColorStop(0, `rgba(${r}, ${g}, ${b}, ${blob.a})`);
      gradient.addColorStop(0.55, `rgba(${r}, ${g}, ${b}, ${blob.a * 0.32})`);
      gradient.addColorStop(1, `rgba(${r}, ${g}, ${b}, 0)`);
      ctx.fillStyle = gradient;
      ctx.fillRect(0, 0, W, H);
    }

    const veil = ctx.createLinearGradient(0, H * 0.55, 0, H);
    veil.addColorStop(0, 'rgba(4, 7, 12, 0)');
    veil.addColorStop(1, 'rgba(4, 7, 12, 0.72)');
    ctx.fillStyle = veil;
    ctx.fillRect(0, 0, W, H);

    // 细网格，给玻璃一点可读的折射纹理
    ctx.strokeStyle = 'rgba(190, 214, 255, 0.035)';
    ctx.lineWidth = 1;
    const step = 64;
    ctx.beginPath();
    for (let x = 0.5; x < W; x += step) { ctx.moveTo(x, 0); ctx.lineTo(x, H); }
    for (let y = 0.5; y < H; y += step) { ctx.moveTo(0, y); ctx.lineTo(W, y); }
    ctx.stroke();
  }

  // 给玻璃的采样函数：坐标是视口 CSS 像素，画同一张背景即可。
  function backdrop(context) {
    context.drawImage(bg, 0, 0, bg.width, bg.height, 0, 0, W, H);
  }

  let lastPaint = 0;
  let lastRefresh = 0;
  function loop(now) {
    if (!reduceMotion.matches) {
      if (now - lastPaint > 33) {
        paintBackground(now);
        lastPaint = now;
        if (glass && glass.refresh && now - lastRefresh > 120) {
          lastRefresh = now;
          glass.refresh();
        }
      }
      requestAnimationFrame(loop);
    }
  }

  resize();
  paintBackground(0);
  window.addEventListener('resize', () => {
    resize();
    paintBackground(performance.now());
    if (glass && glass.refresh) glass.refresh();
  });
  if (!reduceMotion.matches) requestAnimationFrame(loop);

  /* ── 玻璃组件挂载 ── */

  const handles = [];
  const baseOptions = { theme: 'dark', quality: 'auto', backdrop, reflection: 'soft', appearance: 'persistent' };
  let frostHandle = null;
  let pressHandle = null;
  let tabsHandle = null;

  function mount(fn, target, options) {
    try {
      const handle = fn(target, { ...baseOptions, ...options });
      if (handle) handles.push(handle);
      return handle;
    } catch (err) {
      console.warn('Qyin glass:', err.message);
      return null;
    }
  }

  if (glass) {
    for (const el of document.querySelectorAll('.qg-btn')) mount(glass.button, el);

    tabsHandle = mount(glass.tabs, '#styleTabs', {
      reflection: 'soft',
      onSelect: (index) => applyPreset(index),
    });

    frostHandle = mount(glass.slider, '#frost');
    pressHandle = mount(glass.switch, '#pressOnly');

    const frostEl = document.getElementById('frost');
    const pressEl = document.getElementById('pressOnly');
    frostEl?.addEventListener('input', (event) => updateFrost(event.target.value));
    pressEl?.addEventListener('change', (event) => updateAppearance(event.target.checked));
  }

  // 组件表的镜片尺寸在挂载时测量；视口变化后重新挂载，避免旧宽度把页面撑出横向滚动。
  let remountTimer = 0;
  window.addEventListener('resize', () => {
    if (!glass || !tabsHandle) return;
    clearTimeout(remountTimer);
    remountTimer = window.setTimeout(() => {
      const index = handles.indexOf(tabsHandle);
      if (index >= 0) handles.splice(index, 1);
      try { tabsHandle.destroy(); } catch { /* 已卸载 */ }
      tabsHandle = mount(glass.tabs, '#styleTabs', {
        reflection: presets[currentPreset]?.reflection || 'soft',
        onSelect: (i) => applyPreset(i),
      });
      applyPreset(currentPreset);
    }, 240);
  }, { passive: true });

  /* ── 三套搭配 + 参数 ── */

  const presets = [
    { reflection: 'soft', appearance: 'persistent', thickness: 1, refraction: 1, frost: 1, hint: '自然融合 · 柔和反光，常驻显现' },
    { reflection: 'subtle', appearance: 'interaction', thickness: 1, refraction: 1, frost: 1, hint: '低调微光 · 静止接近原样，按住才浮起' },
    { reflection: 'crystal', appearance: 'persistent', thickness: 1.15, refraction: 1.2, frost: 1, hint: '晶莹通透 · 强方向高光，边沿色散明显' },
  ];

  const hint = document.getElementById('demoHint');
  const pressOnly = document.getElementById('pressOnly');
  const frostInput = document.getElementById('frost');
  const frostOut = document.getElementById('frostOut');
  let currentFrost = 1;
  let currentPreset = 0;

  function applyPreset(index) {
    currentPreset = index;
    const preset = presets[index] || presets[0];
    currentFrost = preset.frost;
    applyOptions({
      reflection: preset.reflection,
      appearance: preset.appearance,
      thickness: preset.thickness,
      refraction: preset.refraction,
      frost: currentFrost,
    });
    if (hint) hint.textContent = preset.hint;
    if (pressOnly) pressOnly.checked = preset.appearance === 'interaction';
    pressHandle?.sync();
    syncFrostUi();
  }

  function applyOptions(options) {
    for (const handle of handles) {
      try { handle.update(options); } catch { /* 卸载竞态忽略 */ }
    }
  }

  function updateFrost(raw) {
    const value = Number(raw);
    if (!Number.isFinite(value)) return;
    currentFrost = Math.max(0, Math.min(2, value / 50));
    applyOptions({ frost: currentFrost });
    if (frostOut) frostOut.textContent = Math.round((currentFrost / 2) * 100) + '%';
    const stage = document.querySelector('.demo-stage');
    if (stage) stage.style.setProperty('--demo-blur', (currentFrost * 6).toFixed(1) + 'px');
  }

  function updateAppearance(checked) {
    applyOptions({ appearance: checked ? 'interaction' : 'persistent' });
    if (hint) {
      hint.textContent = checked
        ? '按住才显现 · 松开后玻璃收回'
        : presets[currentPreset].hint;
    }
  }

  function syncFrostUi() {
    if (!frostInput) return;
    frostInput.value = String(Math.round((currentFrost / 2) * 100));
    if (frostOut) frostOut.textContent = Math.round((currentFrost / 2) * 100) + '%';
    frostHandle?.sync();
  }

  applyPreset(0);

  /* ── 卡片演示数据 ── */

  const clock = document.getElementById('mockClock');
  const date = document.getElementById('mockDate');
  const weekdays = ['星期日', '星期一', '星期二', '星期三', '星期四', '星期五', '星期六'];

  function tickClock() {
    const now = new Date();
    if (clock) clock.textContent = String(now.getHours()).padStart(2, '0') + ':' + String(now.getMinutes()).padStart(2, '0');
    if (date) date.textContent = `${weekdays[now.getDay()]} · ${now.getMonth() + 1}月${now.getDate()}日`;
  }
  tickClock();
  setInterval(tickClock, 1000);

  const cpuVal = document.getElementById('cpuVal');
  const memVal = document.getElementById('memVal');
  const cpuBar = document.getElementById('cpuBar');
  const memBar = document.getElementById('memBar');
  let cpu = 24;
  let mem = 61;

  if (!reduceMotion.matches) {
    setInterval(() => {
      cpu = Math.max(6, Math.min(78, cpu + (Math.random() * 14 - 7)));
      mem = Math.max(35, Math.min(88, mem + (Math.random() * 4 - 2)));
      if (cpuVal) cpuVal.textContent = Math.round(cpu) + '%';
      if (memVal) memVal.textContent = Math.round(mem) + '%';
      if (cpuBar) cpuBar.style.width = cpu.toFixed(0) + '%';
      if (memBar) memBar.style.width = mem.toFixed(0) + '%';
    }, 1800);
  }

  /* ── 下载链接：读取 GitHub 最新 Release ── */

  const repo = 'JudeKwong/LiquidWidget';
  fetch(`https://api.github.com/repos/${repo}/releases/latest`, {
    headers: { Accept: 'application/vnd.github+json' },
  })
    .then((res) => (res.ok ? res.json() : null))
    .then((release) => {
      if (!release) return;
      const version = String(release.tag_name || '').replace(/^v/i, '');
      if (!version) return;
      for (const node of document.querySelectorAll('[data-version]')) node.textContent = version;

      const find = (suffix) => (release.assets || []).find((asset) => asset.name.endsWith(suffix));
      const wire = (id, suffix) => {
        const asset = find(suffix);
        const node = document.getElementById(id);
        if (asset && node) node.href = asset.browser_download_url;
      };
      wire('dlMsi', 'installer.msi');
      wire('dlX64', 'x64-portable.exe');
      wire('dlArm', 'arm64-portable.exe');
    })
    .catch(() => { /* 离线时保留 releases/latest 链接 */ });
})();
