# Liquid Widget 官网

静态站点，无构建步骤。`index.html` + `styles.css` + `app.js` + `glass/`（随包的 MIT 玻璃组件）。

当前线上地址：

- GitHub Pages：<https://judekwong.github.io/LiquidWidget/>（`.github/workflows/pages.yml` 自动部署 `website/`）
- Cloudflare Pages：<https://liquid-widget.pages.dev>
- 自定义域名：`https://liquidwidget.judekwong.com`（Cloudflare Pages，待补 DNS）

## 本地预览

```powershell
# 仓库根目录
python -m http.server 8791 --bind 127.0.0.1 --directory website
# 打开 http://127.0.0.1:8791/
```

## 部署到 Cloudflare Pages

### 方式一：命令行（推荐）

```powershell
npx wrangler login
npx wrangler pages project create liquid-widget --production-branch main
npx wrangler pages deploy website --project-name liquid-widget --branch main
```

首次部署后会得到一个 `*.pages.dev` 域名，再绑定自定义域名：

```powershell
# 用 API Token 或控制台：Workers & Pages → liquid-widget → Custom domains
# 添加 liquidwidget.judekwong.com（Cloudflare 会自动创建 CNAME）
```

### 方式二：控制台直传

Workers & Pages → Create → Pages → Upload assets，把 `website/` 里的文件（不是外层文件夹）整体拖进去，项目名 `liquid-widget`。

## 域名与重定向

- 正式域名：`liquidwidget.judekwong.com`
- 短横线域名：`liquid-widget.judekwong.com` → 301 到正式域名

301 建议用 Cloudflare 的 **Redirect Rules**（Zone `judekwong.com` → Rules → Redirect Rules）：

```
当 hostname 等于 liquid-widget.judekwong.com
则 静态重定向 https://liquidwidget.judekwong.com${uri.path} 301
```

页面里也内置了 JS 兜底：以 `liquid-widget.` 开头的主机会立即替换为正式域名（无 301，仅防漏）。

## 文件说明

| 文件 | 用途 |
| --- | --- |
| `index.html` | 首页（导航 / 首屏 / 11 个功能 / 玻璃演示 / 下载） |
| `styles.css` | 版式、玻璃卡片、响应式 |
| `app.js` | 背景 canvas、玻璃组件挂载、演示参数、GitHub Release 下载链接 |
| `glass/` | Qyin Liquid Glass 2.0.0（MIT，保留文件头） |
| `_headers` | Cloudflare Pages 安全头与缓存策略 |
| `robots.txt` / `sitemap.xml` | 搜索引擎 |

## 玻璃说明

页面背景由一张固定 canvas 实时绘制（渐变光斑 + 细网格），玻璃组件通过 `backdrop` 函数采样这张 canvas，所以镜片下是真实弯曲的页面背景，而不是一张贴图。没有 WebGL 时自动退回 CSS 分层外观，交互与键盘操作不受影响。

## 更新内容

修改 HTML/CSS/JS 后重新部署即可。下载按钮会自动读取 GitHub 最新 Release 的资产名并替换链接，不需要每次改版本号。
