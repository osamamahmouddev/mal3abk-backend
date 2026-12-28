import { expect, test, waitForCall } from "./fixtures";

test("an admin can upload and schedule a teams banner", async ({ page, api }) => {
  await api.signInAs("Admin");
  api.on("GET", /^\/api\/v1\/admin\/feature-flags$/, () => []);
  api.on("GET", /^\/api\/v1\/admin\/venues$/, () => ({ items: [] }));
  api.on("GET", /^\/api\/v1\/admin\/featured-venues$/, () => []);
  api.on("POST", /^\/api\/v1\/media\/uploads$/, () => ({
    uploadUrl: "https://api.mal3abk.test/api/v1/media/uploads/f0000000-0000-4000-8000-000000000006?token=test",
  }));
  api.on("PUT", /^\/api\/v1\/media\/uploads\/f0000000-0000-4000-8000-000000000006$/, () => ({
    urls: { large: "/api/v1/media/f0000000-0000-4000-8000-000000000006/large" },
  }));
  api.on("POST", /^\/api\/v1\/admin\/featured-venues$/, () => ({ id: "p1" }));

  await page.goto("/admin/featured");
  await page.getByLabel("وجهة الإعلان").selectOption("Teams");
  await page.locator('input[type="file"]').setInputFiles({
    name: "banner.png",
    mimeType: "image/png",
    buffer: Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR9sAAAAASUVORK5CYII=", "base64"),
  });
  await page.getByRole("button", { name: "جدولة الإعلان" }).click();

  const upload = await waitForCall(page, api.calls, (call) => call.method === "PUT" && call.path.startsWith("/api/v1/media/uploads/"));
  expect(upload.headers["x-csrf-token"]).toBe("e2e-csrf");
  const placement = await waitForCall(page, api.calls, (call) => call.method === "POST" && call.path === "/api/v1/admin/featured-venues");
  expect(placement.body).toMatchObject({
    destinationType: "Teams",
    imageUrl: "/api/v1/media/f0000000-0000-4000-8000-000000000006/large",
    slot: "Home",
    venueId: null,
  });
  await expect(page.getByText("تمت جدولة الإعلان بنجاح.")).toBeVisible();
});
