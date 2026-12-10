import { createApiClient, type ApiClient } from "@malabak/api-client";
import { CSRF_COOKIE, CSRF_HEADER } from "./config";

function readCookie(name: string): string | undefined {
  if (typeof document === "undefined") return undefined;
  const match = document.cookie.match(new RegExp(`(?:^|;\\s*)${name}=([^;]*)`));
  return match ? match[1] : undefined;
}

/**
 * Typed API client for the browser. Calls go to the app's own `/bff` proxy (never straight to the
 * API), carry the CSRF token on writes, and send the user to sign in when the session has ended.
 */
export function createBrowserApi(loginPath: string, basePath = "", csrfCookie?: string): ApiClient {
  const trimmedBase = basePath.replace(/^\/+|\/+$/g, "");
  const normalizedBase = trimmedBase ? `/${trimmedBase}` : "";
  const client = createApiClient({ baseUrl: `${normalizedBase}/bff` });
  // The app's own CSRF cookie name. Pass it when the app runs at the root of its own subdomain (no basePath).
  const appCsrfName = csrfCookie ?? (normalizedBase ? `malabak-${normalizedBase.slice(1)}-csrf` : CSRF_COOKIE);
  client.use({
    onRequest({ request }) {
      if (!request.headers.has("Accept-Language")) {
        request.headers.set("Accept-Language", "ar-EG,ar;q=0.9");
      }
      if (!request.headers.has("X-Locale")) {
        request.headers.set("X-Locale", "ar");
      }
      if (request.method !== "GET" && request.method !== "HEAD") {
        const token = readCookie(appCsrfName) ?? readCookie(CSRF_COOKIE);
        if (token) request.headers.set(CSRF_HEADER, decodeURIComponent(token));
      }
      return request;
    },
    async onResponse({ response }) {
      const fullLoginPath = `${normalizedBase}${loginPath.startsWith("/") ? loginPath : `/${loginPath}`}`;
      if (response.status === 401 && typeof window !== "undefined" && !window.location.pathname.startsWith(fullLoginPath)) {
        const body = await response.clone().json().catch(() => null);
        const title = body && typeof body === "object" && "title" in body ? String((body as { title?: unknown }).title) : undefined;
        if (title === "Bff.SessionExpired" || title === "Bff.NotSignedIn") {
          const next = encodeURIComponent(window.location.pathname + window.location.search);
          window.location.assign(`${fullLoginPath}?next=${next}`);
        }
      }
      return response;
    },
  });
  return client;
}
