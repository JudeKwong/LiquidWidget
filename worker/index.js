/**
 * Liquid Widget 边缘入口（Cloudflare Worker）
 *
 * 该 Worker 绑定两个自定义域名：
 *   - liquidwidget.judekwong.com    → 反向代理 Cloudflare Pages（内容唯一来源）
 *   - liquid-widget.judekwong.com   → 301 到正式域名，保留路径与查询串
 *   - 任何 http:// 请求先 301 到 https://（区域未开启 Always Use HTTPS）
 *
 * 之所以用 Worker 承接域名：Pages 自定义域名要求先存在指向
 * liquid-widget.pages.dev 的 CNAME，而当前 API Token 无 DNS 写权限；
 * Worker 自定义域名会自行创建 DNS 记录与证书，效果等同且可随时切回
 * Pages 原生自定义域名（届时把 content 改成 Pages 项目名即可）。
 */

const CANONICAL_HOST = "liquidwidget.judekwong.com";
const LEGACY_HOST = "liquid-widget.judekwong.com";
const ORIGIN = "https://liquid-widget.pages.dev";

const CANONICAL_ORIGIN = `https://${CANONICAL_HOST}`;

/** 需要从上游请求里剔除的逐跳/主机相关头。 */
const STRIPPED_REQUEST_HEADERS = [
  "host",
  "cf-connecting-ip",
  "cf-ipcountry",
  "cf-ray",
  "cf-visitor",
  "cf-worker",
  "x-forwarded-proto",
  "x-real-ip",
];

function buildRequestHeaders(request) {
  const headers = new Headers(request.headers);
  for (const name of STRIPPED_REQUEST_HEADERS) headers.delete(name);
  return headers;
}

function redirectToCanonical(url) {
  const target = new URL(url.pathname + url.search, CANONICAL_ORIGIN);
  return new Response(null, {
    status: 301,
    headers: {
      Location: target.toString(),
      "Cache-Control": "public, max-age=86400",
      "X-Robots-Tag": "noindex",
    },
  });
}

async function proxyToPages(request, url) {
  const originUrl = new URL(url.pathname + url.search, ORIGIN);
  const method = request.method;
  const hasBody = method !== "GET" && method !== "HEAD";

  return fetch(originUrl.toString(), {
    method,
    headers: buildRequestHeaders(request),
    body: hasBody ? request.body : undefined,
    redirect: "manual",
  });
}

function forceHttps(url) {
  const target = new URL(url.pathname + url.search, `https://${url.hostname}`);
  return new Response(null, {
    status: 301,
    headers: {
      Location: target.toString(),
      "Cache-Control": "public, max-age=86400",
    },
  });
}

export default {
  async fetch(request) {
    const url = new URL(request.url);
    const host = url.hostname.toLowerCase();

    if (host === LEGACY_HOST) {
      return redirectToCanonical(url);
    }

    // 非正式域名（含 *.workers.dev 预览）统一收敛到正式域名，
    // 避免同一份内容出现多个可索引地址。
    if (host !== CANONICAL_HOST) {
      return Response.redirect(`${CANONICAL_ORIGIN}${url.pathname}${url.search}`, 301);
    }

    if (url.protocol === "http:") {
      return forceHttps(url);
    }

    return proxyToPages(request, url);
  },
};
