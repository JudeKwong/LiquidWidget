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

  /* ── 玻璃按钮 ── */

  const baseOptions = { theme: 'dark', quality: 'auto', backdrop, reflection: 'soft', appearance: 'persistent' };

  if (glass) {
    for (const el of document.querySelectorAll('.qg-btn')) {
      try {
        glass.button(el, baseOptions);
      } catch (err) {
        console.warn('Qyin glass:', err.message);
      }
    }
  }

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