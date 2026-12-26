# Liquid Widget 官网

静态站点，无构建步骤。`index.html` + `styles.css` + `app.js` + `glass/`（随包的 MIT 玻璃组件）。

## 线上地址

| 地址 | 角色 |
| --- | --- |
| <https://liquidwidget.judekwong.com> | 正式域名（canonical、OG、sitemap 都用它） |
| <https://liquid-widget.judekwong.com> | 301 到正式域名，保留路径与查询串 |
| <https://liquid-widget.pages.dev> | Cloudflare Pages 预览地址（与正式域名同一份内容） |

## 架构

内容只有一份，放在 Cloudflare Pages 项目 `liquid-widget`；两个域名由 `worker/` 里的边缘 Worker 接管：
正式域名反向代理 Pages，短横线域名 301。改内容只重新部署 Pages，域名侧不用动。

```
浏览器 → liquidwidget.judekwong.com  ─ Worker fetch ─→ liquid-widget.pages.dev
浏览器 → liquid-widget.judekwong.com ─ Worker 301  ─→ https://liquidwidget.judekwong.com/<path>?<query>
```

没有用 Pages 原生自定义域名，是因为 Pages 自定义域名要求该域名下先存在指向 `liquid-widget.pages.dev`
的 CNAME，而当前 wrangler OAuth 令牌只有 pages/workers 写权限、没有 DNS 写权限；Worker 自定义域名会
自动创建 DNS 记录与证书。两条路线对外表现等价，随时可以切：

1. Cloudflare 面板 → `judekwong.com` → DNS 添加 CNAME `liquidwidget` → `liquid-widget.pages.dev`（代理开启），
   `liquid-widget` 同理；
2. 删掉 `worker/wrangler.toml` 里的 `[[routes]]`，`cd worker && npx wrangler delete`；
3. Pages → `liquid-widget` → Custom domains 添加这两个域名，301 交给 Redirect Rules。

## 本地预览

```powershell
# 仓库根目录
python -m http.server 8791 --bind 127.0.0.1 --directory website
# 打开 http://127.0.0.1:8791/
```

## 部署

改 HTML / CSS / JS 之后：

```powershell
npx wrangler login                                   # 首次
npx wrangler pages deploy website --project-name liquid-widget --branch main
```

只有改到 `worker/` 时才需要动边缘：

```powershell
cd worker
npx wrangler deploy      # 同时维护两个 Worker 自定义域名
```

控制台直传也仍然可用：Workers & Pages → `liquid-widget` → Upload assets，把 `website/` 里的文件
（不是外层文件夹）整体拖进去。

## 域名与重定向

- 正式域名：`liquidwidget.judekwong.com`（Worker 自定义域名 → 代理 Pages）
- 短横线域名：`liquid-widget.judekwong.com`（Worker 自定义域名 → 301）
- `http://` 访问先 301 到 `https://`（区域未开启 Always Use HTTPS，由 Worker 兜住）
- 301 带 `Cache-Control: public, max-age=86400`，浏览器侧记住一天；路径与查询串原样保留。
- 页面里 `app.js` 还留了一层 JS 兜底：万一 Worker 失效而域名又指到了 Pages，以 `liquid-widget.`
  开头的主机会跳到正式域名。

> `judekwong.com` 这个区域开着 Cloudflare 的托管 robots.txt，所以线上 `/robots.txt` 返回的是
> Cloudflare 生成的内容（带 Content Signals），不是本目录这份。要让本目录的版本生效，在本区域
> 面板里关掉该托管项即可。

## 文件说明

| 文件 | 用途 |
| --- | --- |
| `index.html` | 首页（导航 / 首屏 / 首次启动引导 / 25 个功能 / 1.0.6 更新亮点 / 常见问题 / 下载） |
| `styles.css` | 版式、玻璃卡片、响应式 |
| `app.js` | 背景 canvas、玻璃组件挂载、最新版本号 |
| `glass/` | Qyin Liquid Glass 2.0.0（MIT，保留文件头） |
| `_headers` | Cloudflare Pages 安全头与缓存策略 |
| `robots.txt` / `sitemap.xml` | 搜索引擎 |
| `404.html` | Cloudflare Pages 404 页面 |
| `../worker/` | 边缘入口：正式域名反代 Pages、短横线域名 301 |

## 玻璃说明

页面背景由一张固定 canvas 实时绘制（渐变光斑 + 细网格），玻璃组件通过 `backdrop` 函数采样这张 canvas，所以镜片下是真实弯曲的页面背景，而不是一张贴图。没有 WebGL 时自动退回 CSS 分层外观，交互与键盘操作不受影响。

## 更新内容

修改 HTML/CSS/JS 后重新部署即可。下载入口（安装包 / x64 便携版 / arm64 便携版）统一指向
<https://github.com/JudeKwong/LiquidWidget/releases>，发新版不用改站点；「最新版本」的数字用 GitHub API
读最新 tag 自动更新，取不到时保留 HTML 里的兜底值。
