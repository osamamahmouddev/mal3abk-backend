import { expect, test, waitForCall } from "./fixtures";

/** Staff publish players' venue reviews or reject them with a reason; app ratings and suggestions are read here too. */

const REVIEW_ID = "c2000000-0000-4000-8000-000000000001";
const review = {
  id: REVIEW_ID, venueId: "v1", venueName: "ملعب النصر", playerId: "p1", playerName: "كريم عادل", rating: 2, tags: ["bad_surface"],
  comment: "النجيلة مقطعة", status: "Pending", rejectionReason: null, playedAtUtc: "2026-12-05T18:00:00Z",
  createdAtUtc: "2026-12-06T10:00:00Z", moderatedAtUtc: null, ownerReply: null,
};

test.beforeEach(async ({ api }) => {
  await api.signInAs("Admin");
  api.on("GET", /^\/api\/v1\/admin\/reviews$/, () => ({ items: [review], page: 1, pageSize: 20, total: 1, pendingCount: 1 }));
  api.on("GET", /^\/api\/v1\/admin\/app-feedback$/, () => ({
    summary: { average: 3.5, count: 4, distribution: [1, 0, 1, 0, 2], withMessage: 1 },
    items: [{ id: "f1", userId: "u1", userName: "منى", rating: 2, message: "عايزين نحجز أكتر من ساعة", platform: "android", appVersion: "1.1.1", createdAtUtc: "2026-12-07T10:00:00Z" }],
    page: 1, pageSize: 25, total: 1,
  }));
});

test("a pending review is published or rejected with a reason", async ({ page, api }) => {
  api.on("POST", /\/publish$/, () => ({ ...review, status: "Published" }));
  api.on("POST", /\/reject$/, () => ({ ...review, status: "Rejected", rejectionReason: "شتايم" }));

  await page.goto("/admin/reviews");
  await expect(page.getByText("النجيلة مقطعة")).toBeVisible();
  await expect(page.getByText("الأرضية وحشة")).toBeVisible();
  await page.screenshot({ path: "test-results/admin-reviews.png", fullPage: true });

  await page.getByRole("button", { name: "نشر" }).click();
  await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path === `/api/v1/admin/reviews/${REVIEW_ID}/publish`);

  await page.getByRole("button", { name: "رفض" }).first().click();
  await page.getByRole("textbox").last().fill("شتايم في التعليق");
  await page.getByRole("button", { name: "رفض" }).last().click();
  const rejected = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path.endsWith("/reject"));
  expect(rejected.body).toEqual({ reason: "شتايم في التعليق" });
});

test("app ratings show their summary and players' suggestions", async ({ page }) => {
  await page.goto("/admin/feedback");

  await expect(page.getByText("عايزين نحجز أكتر من ساعة")).toBeVisible();
  await expect(page.getByText(/Android · 1\.1\.1/)).toBeVisible();
  await page.screenshot({ path: "test-results/admin-feedback.png", fullPage: true });
});
