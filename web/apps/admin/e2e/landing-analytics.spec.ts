import { expect, test, waitForCall } from "./fixtures";

/** Landing analytics: how far visitors get, where they stop, what they click and where they come from. */

const count = (key: string, sessions: number, signups = 0) => ({ key, sessions, signups });
const summary = {
  days: 7,
  visitors: 200,
  signups: 18,
  conversionRate: 0.09,
  medianEngagedSeconds: 74,
  sectionsReached: [count("hero", 200), count("how", 140), count("teams", 96), count("venues", 70), count("faq", 41), count("join", 30, 18)],
  stoppedAt: [count("hero", 60), count("how", 44), count("teams", 26), count("venues", 29), count("faq", 11), count("join", 30, 18)],
  scrollDepth: [count("25", 150), count("50", 98), count("75", 61), count("100", 30)],
  topClicks: [
    { target: "hero:حمّله من App Store", clicks: 52, sessions: 47 },
    { target: "nav:سجّل ملعبك", clicks: 20, sessions: 18 },
  ],
  sources: [count("facebook", 120, 14), count("direct", 80, 4)],
  devices: [count("mobile", 170, 15), count("desktop", 30, 3)],
  daily: Array.from({ length: 7 }, (_, i) => ({ date: `2026-11-${24 + i}`, visitors: 20 + i * 5, signups: i })),
};

test.beforeEach(async ({ api }) => {
  await api.signInAs("Admin");
  api.on("GET", /^\/api\/v1\/admin\/analytics\/landing$/, () => summary);
});

test("the page shows visitors, where they stop, the clicks and the sources", async ({ page }) => {
  await page.goto("/admin/landing-analytics");

  await expect(page.getByText("الزوار", { exact: true }).first()).toBeVisible();
  await expect(page.getByText("٢٠٠", { exact: true }).first()).toBeVisible();
  await expect(page.getByRole("heading", { name: "وقفوا عند" })).toBeVisible();
  await expect(page.getByRole("cell", { name: "حمّله من App Store" })).toBeVisible();
  await expect(page.getByRole("cell", { name: "مباشر / من غير مصدر" })).toBeVisible();
  await page.screenshot({ path: `test-results/landing-analytics-${test.info().project.name}.png`, fullPage: true });
});

test("changing the period asks for that many days", async ({ page, api }) => {
  await page.goto("/admin/landing-analytics");
  await page.getByRole("button", { name: "آخر ٣٠ يوم" }).click();

  await waitForCall(page, api.calls, (c) => c.path.startsWith("/api/v1/admin/analytics/landing?") && c.path.includes("days=30"));
});
