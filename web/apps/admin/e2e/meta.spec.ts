import { expect, test, waitForCall } from "./fixtures";

/** Settings → Meta ads: the pixel and Conversions API status (never the token), the switch, a test event, recent events. */

const status = (extra: Record<string, unknown> = {}) => ({
  pixelId: "1744295107419881",
  conversionsApiConfigured: true,
  conversionsApiEnabled: false,
  testEventCode: "",
  sent24h: 3,
  failed24h: 1,
  sent7d: 12,
  failed7d: 2,
  lastSentAtUtc: "2026-11-30T10:00:00Z",
  recent: [
    { id: "e1", eventName: "Lead", source: "waitlist", status: "sent", error: null, isTest: false, createdAtUtc: "2026-11-30T10:00:00Z" },
    { id: "e2", eventName: "Lead", source: "waitlist", status: "failed", error: "400: Invalid parameter", isTest: false, createdAtUtc: "2026-11-30T09:00:00Z" },
  ],
  ...extra,
});

test.beforeEach(async ({ api }) => {
  await api.signInAs("Admin");
  api.on("GET", /^\/api\/v1\/admin\/integrations\/meta$/, () => status());
});

test("the page shows the pixel, that the token is set, the counts and recent events", async ({ page }) => {
  await page.goto("/admin/meta");

  await expect(page.getByText("1744295107419881")).toBeVisible();
  await expect(page.getByText("متسجّل على السيرفر")).toBeVisible();
  await expect(page.getByText("400: Invalid parameter")).toBeVisible();
  await page.screenshot({ path: `test-results/meta-${test.info().project.name}.png`, fullPage: true });
});

test("the switch turns server events on, and a test event is sent with the code", async ({ page, api }) => {
  api.on("PUT", /\/feature-flags\/marketing\.meta_capi$/, () => ({ key: "marketing.meta_capi", enabled: true }));
  api.on("POST", /\/integrations\/meta\/test$/, () => ({ sent: true, error: null }));
  await page.goto("/admin/meta");

  await page.getByRole("switch", { name: "إرسال الأحداث لـ Meta" }).click();
  const flag = await waitForCall(page, api.calls, (c) => c.method === "PUT" && c.path.endsWith("/feature-flags/marketing.meta_capi"));
  expect(flag.body).toMatchObject({ enabled: true });

  await page.getByLabel("كود الاختبار").fill("TEST123");
  await page.getByRole("button", { name: "ابعت حدث اختبار" }).click();
  const sent = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path.endsWith("/integrations/meta/test"));
  expect(sent.body).toEqual({ testEventCode: "TEST123" });
});

test("without the token the page says how to add it, and the test button is off", async ({ page, api }) => {
  api.on("GET", /^\/api\/v1\/admin\/integrations\/meta$/, () => status({ conversionsApiConfigured: false, recent: [] }));
  await page.goto("/admin/meta");

  await expect(page.getByText("MALABAK_META_CONVERSIONS_API_TOKEN")).toBeVisible();
  await expect(page.getByRole("button", { name: "ابعت حدث اختبار" })).toBeDisabled();
});
