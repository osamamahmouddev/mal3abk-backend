import { expect, test, waitForCall } from "./fixtures";

/** The venue's reviews: published ones with the rating summary, and the venue's public answers. */

const REVIEW_ID = "44444444-4444-4444-8444-444444444444";
const review = (extra: Record<string, unknown> = {}) => ({
  id: REVIEW_ID, rating: 4, tags: ["clean", "poor_lighting"], comment: "الملعب نضيف بس الإضاءة محتاجة تتحسن", playerName: "كريم",
  playedAtUtc: "2026-12-05T18:00:00Z", createdAtUtc: "2026-12-06T10:00:00Z", ownerReply: null, ownerRepliedAtUtc: null, ...extra,
});

test.beforeEach(async ({ api }) => {
  api.on("GET", /\/venue-manager\/venues\/[^/]+\/reviews$/, () => ({
    summary: { average: 4.3, count: 3, distribution: [0, 0, 1, 0, 2] },
    items: [review()],
    page: 1, pageSize: 20, total: 1, pendingCount: 2,
  }));
});

test("shows the rating summary, the reviews waiting for staff and each published review", async ({ page }) => {
  await page.goto("/venue/reviews");

  await expect(page.getByText("٤٫٣").or(page.getByText("٤.٣"))).toBeVisible();
  await expect(page.getByText("٣ تقييم منشور")).toBeVisible();
  await expect(page.getByText(/فيه ٢ تقييم جديد بيتراجع/)).toBeVisible();
  await expect(page.getByText("الملعب نضيف بس الإضاءة محتاجة تتحسن")).toBeVisible();
  await expect(page.getByText("الإضاءة ضعيفة")).toBeVisible();
  await page.screenshot({ path: "test-results/venue-reviews.png", fullPage: true });
});

test("the venue answers a review publicly", async ({ page, api }) => {
  api.on("POST", /\/reviews\/[^/]+\/reply$/, () => review({ ownerReply: "شكرًا، غيّرنا الكشافات" }));

  await page.goto("/venue/reviews");
  await page.getByRole("button", { name: "رد على التقييم" }).click();
  await page.getByLabel("ردك").fill("شكرًا، غيّرنا الكشافات");
  await page.getByRole("button", { name: "نشر الرد" }).click();

  const call = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path.endsWith("/reply"));
  expect(call.body).toEqual({ reply: "شكرًا، غيّرنا الكشافات" });
});
