import { NextResponse } from "next/server";

/** Forwards anonymous landing analytics to the API. Same-origin only; the body is small and never logged. */
export async function POST(req: Request) {
  const origin = req.headers.get("origin");
  const host = req.headers.get("host");
  if (origin && host && !origin.includes(host)) {
    return new NextResponse(null, { status: 403 });
  }

  const body = await req.text();
  if (body.length > 16_000) {
    return new NextResponse(null, { status: 413 });
  }

  const apiUrl = process.env.API_URL || process.env.NEXT_PUBLIC_API_URL;
  if (!apiUrl) {
    return new NextResponse(null, { status: 204 });
  }

  // The client address is used by the API for rate limiting only; it is not stored.
  const forwardedFor = req.headers.get("x-forwarded-for") || req.headers.get("cf-connecting-ip");
  try {
    await fetch(`${apiUrl}/api/v1/analytics/landing`, {
      method: "POST",
      headers: { "Content-Type": "application/json", ...(forwardedFor ? { "X-Forwarded-For": forwardedFor } : {}) },
      body,
    });
  } catch {
    // Analytics must never surface an error to a visitor.
  }

  return new NextResponse(null, { status: 204 });
}
