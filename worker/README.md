# worker/ · 官网边缘入口

一个很小的 Cloudflare Worker，只做两件事，内容本身仍然托管在 Cloudflare Pages
（项目 `liquid-widget`，目录 `../website/`）：

| 请求主机 | 行为 |
| --- | --- |
| `liquidwidget.judekwong.com` | 反向代理 `https://liquid-widget.pages.dev`（保留方法、路径、查询串、响应头与状态码） |
| `liquid-widget.judekwong.com` | `301` 到 `https://liquidwidget.judekwong.com/<path>?<query>`，`Cache-Control: max-age=86400` |
| `liquid-widget-edge.<account>.workers.dev` | `301` 收敛到正式域名，避免内容出现第二个可索引地址 |
| 任意 `http://` 请求 | `301` 到同主机名的 `https://`（该区域没开 Always Use HTTPS） |

## 为什么有这一层

Pages 原生自定义域名要求域名下先存在指向 `liquid-widget.pages.dev` 的 CNAME；当前 wrangler
OAuth 令牌没有 DNS 写权限（`/zones/{id}/dns_records` 返回 403），Redirect Rules 也不可写。
Worker 自定义域名由 Cloudflare 自己创建 DNS 记录与证书，所以在现有权限下用这条路线把域名接上。

补上 CNAME 之后想切回 Pages 原生绑定，见 `../website/README.md` 的「架构」一节。

## 部署

```powershell
cd worker
npx wrangler deploy
```

`wrangler.toml` 里的两条 `[[routes]] custom_domain = true` 就是两个自定义域名，重复部署是幂等的。
自定义域名本身也可以单看：Workers & Pages → `liquid-widget-edge` → Settings → Domains & Routes。
