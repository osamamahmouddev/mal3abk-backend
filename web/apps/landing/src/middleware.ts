import { NextRequest, NextResponse } from "next/server";

const LEGACY_HOST_REDIRECTS: Record<string, string> = {
  "mal3abk-app.vercel.app": "mal3apk.com",
};

export function middleware(request: NextRequest) {
  const requestHost = request.headers.get("x-forwarded-host") ?? request.headers.get("host") ?? request.nextUrl.hostname;
  const hostname = requestHost.split(",", 1)[0].trim().split(":", 1)[0].toLowerCase();
  const destinationHost = LEGACY_HOST_REDIRECTS[hostname];
  if (!destinationHost) return NextResponse.next();

  // The old combined app domain hosted venue registration as well as the
  // landing page. Keep those deep links useful after the apps moved to their
  // own production domains.
  const targetHost =
    request.nextUrl.pathname === "/register" ||
    request.nextUrl.pathname.startsWith("/register/")
      ? "venue.mal3apk.com"
      : destinationHost;

  const destination = new URL(
    `${request.nextUrl.pathname}${request.nextUrl.search}`,
    `https://${targetHost}`,
  );
  return NextResponse.redirect(destination, 308);
}

export const config = { matcher: "/:path*" };
