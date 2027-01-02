import { expect, test } from "./fixtures";

/** A notification opens the dashboard page that handles what it is about (the API's links are for the phone app). */

const BOOKING_ID = "99999999-9999-4999-8999-999999999999";
const VENUE = "11111111-1111-4111-8111-111111111111";

const notification = (type: string, category: string, title: string, deepLink: string) => ({
  id: crypto.randomUUID(), type, category, title, body: "نص الإشعار", deepLink, isRead: true, createdAtUtc: "2030-01-10T10:00:00Z",
});

test.beforeEach(async ({ api }) => {
  api.on("GET", /^\/api\/v1\/me\/notifications$/, () => ({
    items: [
      notification("payment.proof_submitted", "Payments", "إيصال دفع جديد", `malabak://booking/${BOOKING_ID}`),
      notification("venue.info_requested", "Venues", "مطلوب معلومات إضافية", `malabak://venue-manager/venue/${VENUE}`),
      notification("payout.recorded", "Payments", "حوّلنالك فلوسك", `malabak://venue-manager/venue/${VENUE}`),
    ],
    page: 1, pageSize: 50, totalCount: 3, unreadCount: 0,
  }));
  api.on("GET", /\/proofs$/, () => []);
});

test("a payment proof notification opens the reservations: the platform team reviews the deposit", async ({ page }) => {
  await page.goto("/venue/notifications");
  await page.getByRole("button", { name: /إيصال دفع جديد/ }).click();

  await expect(page).toHaveURL(/\/venue\/reservations/, { timeout: 20_000 }); // the dev server compiles the page on first visit
});

test("an info request opens the setup and a payout notice opens the payouts", async ({ page }) => {
  await page.goto("/venue/notifications");
  await page.getByRole("button", { name: /مطلوب معلومات إضافية/ }).click();
  await expect(page).toHaveURL(/\/venue\/setup/, { timeout: 20_000 }); // the dev server compiles the page on first visit

  await page.goto("/venue/notifications");
  await page.getByRole("button", { name: /حوّلنالك فلوسك/ }).click();
  await expect(page).toHaveURL(/\/venue\/payouts/, { timeout: 20_000 }); // the dev server compiles the page on first visit
});

test("a notification load failure has a retry state and is not shown as an empty inbox", async ({ page, api }) => {
  let attempts = 0;
  let recovered = false;
  api.on("GET", /^\/api\/v1\/me\/notifications$/, async (route) => {
    attempts += 1;
    if (!recovered) {
      await route.fulfill({ status: 503, contentType: "application/problem+json", body: JSON.stringify({ title: "temporarily unavailable", status: 503 }) });
      return undefined;
    }
    return { items: [], page: 1, pageSize: 50, totalCount: 0, unreadCount: 0 };
  });

  await page.goto("/venue/notifications");
  await expect(page.getByText("تعذّر تحميل الإشعارات")).toBeVisible();
  await expect(page.getByText("مفيش إشعارات", { exact: true })).toHaveCount(0);
  recovered = true;
  await page.getByRole("button", { name: "إعادة المحاولة" }).click();
  await expect(page.getByText("مفيش إشعارات", { exact: true })).toBeVisible();
  expect(attempts).toBeGreaterThan(1);
});
