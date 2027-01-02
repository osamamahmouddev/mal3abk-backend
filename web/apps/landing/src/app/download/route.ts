import { NextRequest, NextResponse } from "next/server";

import { APP_STORE_URL, GOOGLE_PLAY_URL } from "@/lib/links";

const IOS_USER_AGENT = /iphone|ipad|ipod|macintosh.*mobile/i;

const getStoreUrl = (userAgent: string): string | null => {
  if (userAgent.includes("android")) {
    return GOOGLE_PLAY_URL;
  }

  if (IOS_USER_AGENT.test(userAgent)) {
    return APP_STORE_URL;
  }

  return null;
};

export function GET(request: NextRequest): NextResponse {
  const userAgent = request.headers.get("user-agent")?.toLowerCase() ?? "";
  const storeUrl = getStoreUrl(userAgent);

  if (storeUrl) {
    return NextResponse.redirect(storeUrl, 307);
  }

  const landingUrl = new URL("/", request.url);
  landingUrl.hash = "join";

  return NextResponse.redirect(landingUrl, 307);
}
