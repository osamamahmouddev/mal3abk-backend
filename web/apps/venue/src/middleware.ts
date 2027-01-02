import { createAuthMiddleware } from "@malabak/bff/middleware";
import { NextResponse, type NextRequest } from "next/server";
import { bffConfig } from "@/lib/bff-config";

/** Pages reachable without signing in. Everything else under /venue needs a session. */
const PUBLIC_PATHS = ["/login", "/register", "/verify-email", "/reset-password", "/accept-invitation", "/impersonate", "/bff"];

const authMiddleware = createAuthMiddleware(bffConfig, PUBLIC_PATHS);

export function middleware(request: NextRequest) {
  const requestHost = request.headers.get("x-forwarded-host") ?? request.headers.get("host") ?? request.nextUrl.hostname;
  const hostname = requestHost.split(",", 1)[0].trim().split(":", 1)[0].toLowerCase();
  if (hostname === "mal3abk-app-venue.vercel.app") {
    const destination = new URL(
      `${request.nextUrl.pathname}${request.nextUrl.search}`,
      "https://venue.mal3apk.com",
    );
    return NextResponse.redirect(destination, 308);
  }

  return authMiddleware(request);
}

export const config = {
  // Skip Next.js internals and static files; the BFF proxy answers 401 itself.
  matcher: ["/((?!_next/static|_next/image|favicon.ico|.*\.(?:svg|png|jpg|jpeg|webp|ico)$).*)"],
};
