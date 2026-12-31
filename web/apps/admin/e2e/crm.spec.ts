import { expect, test, waitForCall } from "./fixtures";

/** The admin CRM: a board of venue contacts by stage, follow-ups, notes and stage moves. */

const CONTACT_ID = "c1000000-0000-4000-8000-000000000001";
const SECOND_CONTACT_ID = "c2000000-0000-4000-8000-000000000002";
const contact = (stage: string, extra: Record<string, unknown> = {}) => ({
  id: CONTACT_ID, name: "كابتن أحمد", venueName: "ملعب النصر", area: "مدينة نصر", phone: "+201012345678", stage, source: "Manual",
  nextFollowUpAtUtc: "2020-01-01T10:00:00Z", assignedToUserId: null, assignedToName: null, stageChangedAtUtc: "2026-11-20T10:00:00Z",
  updatedAtUtc: "2026-11-20T10:00:00Z", createdAtUtc: "2026-11-19T10:00:00Z", lostReason: null, region: "حلوان", ...extra,
});

test.beforeEach(async ({ api }) => {
  await api.signInAs("Admin");
  api.on("GET", /^\/api\/v1\/admin\/crm\/summary$/, () => ({
    byStage: { New: 1, Contacted: 0, Interested: 0, Onboarding: 0, Active: 0, Lost: 0 }, followUpsDue: 1, newThisWeek: 1, waitlistNotImported: 3,
  }));
  api.on("GET", /^\/api\/v1\/admin\/crm\/regions$/, () => ({ items: [{ name: "حلوان", count: 1 }, { name: "مايو", count: 2 }], unassigned: 0 }));
  api.on("GET", /^\/api\/v1\/admin\/crm\/contacts$/, () => ({ items: [contact("New")], page: 1, pageSize: 100, total: 1 }));
  api.on("GET", new RegExp(`^/api/v1/admin/crm/contacts/${CONTACT_ID}$`), () => ({ contact: contact("New"), notes: [] }));
});

test("contacts show on the board by stage, with an overdue follow-up flagged", async ({ page }) => {
  await page.goto("/admin/crm");

  const column = page.getByRole("region", { name: "جديد" });
  await expect(column.getByRole("button", { name: /كابتن أحمد/ })).toBeVisible();
  await expect(column.getByText(/متأخر من/)).toBeVisible();
  await expect(page.getByRole("button", { name: /استيراد ٣ من قائمة الانتظار/ })).toBeVisible();
  await page.screenshot({ path: "test-results/crm-board.png", fullPage: true });
});

test("moving a contact to «not interested» asks why, and a call is logged on its timeline", async ({ page, api }) => {
  api.on("POST", new RegExp(`/contacts/${CONTACT_ID}/stage$`), () => ({ contact: contact("Lost", { lostReason: "عنده نظام تاني" }), notes: [] }));
  api.on("POST", new RegExp(`/contacts/${CONTACT_ID}/notes$`), () => ({
    contact: contact("New"),
    notes: [{ id: "n1", kind: "Call", text: "هيبعت الصور بكره", authorUserId: "a", authorName: "Admin", createdAtUtc: "2026-11-21T10:00:00Z" }],
  }));

  await page.goto("/admin/crm");
  await page.getByRole("button", { name: /كابتن أحمد/ }).click();
  const drawer = page.getByRole("dialog", { name: "كابتن أحمد" });
  await expect(drawer.getByRole("link", { name: "واتساب" })).toHaveAttribute("href", "https://wa.me/201012345678");

  await drawer.getByPlaceholder("اتقال إيه؟").fill("هيبعت الصور بكره");
  await drawer.getByRole("button", { name: "سجّل مكالمة" }).click();
  const note = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path.endsWith("/notes"));
  expect(note.body).toEqual({ text: "هيبعت الصور بكره", kind: 1 });

  await drawer.getByRole("button", { name: "مش مهتم" }).click();
  await page.getByRole("textbox").last().fill("عنده نظام تاني");
  await page.getByRole("button", { name: "حفظ", exact: true }).last().click();
  const move = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path.endsWith("/stage"));
  expect(move.body).toEqual({ stage: 5, reason: "عنده نظام تاني" });
  await page.screenshot({ path: "test-results/crm-drawer.png" });
});

test("CRM note drafts and saved notes stay on the selected contact", async ({ page, api }) => {
  const first = contact("New");
  const second = contact("Contacted", { id: SECOND_CONTACT_ID, name: "كابتن محمود", venueName: "ملعب الأبطال", phone: "+201099999999" });
  let secondNotes: { id: string; kind: string; text: string; authorUserId: string; authorName: string; createdAtUtc: string }[] = [];
  api.on("GET", /^\/api\/v1\/admin\/crm\/contacts$/, () => ({ items: [first, second], page: 1, pageSize: 100, total: 2 }));
  api.on("GET", new RegExp(`^/api/v1/admin/crm/contacts/${SECOND_CONTACT_ID}$`), () => ({ contact: second, notes: secondNotes }));
  api.on("GET", new RegExp(`^/api/v1/admin/crm/contacts/${CONTACT_ID}$`), () => ({
    contact: first,
    notes: [{ id: "n-first", kind: "Note", text: "ملاحظة خاصة بملعب النصر", authorUserId: "a", authorName: "Admin", createdAtUtc: "2026-11-21T10:00:00Z" }],
  }));
  api.on("POST", new RegExp(`/contacts/${SECOND_CONTACT_ID}/notes$`), () => {
    secondNotes = [{ id: "n-second", kind: "Note", text: "متابعة ملعب الأبطال", authorUserId: "a", authorName: "Admin", createdAtUtc: "2026-11-21T11:00:00Z" }];
    return { contact: second, notes: secondNotes };
  });

  await page.goto("/admin/crm");
  await page.getByRole("button", { name: /كابتن أحمد/ }).click();
  const firstDrawer = page.getByRole("dialog", { name: "كابتن أحمد" });
  await expect(firstDrawer.getByText("ملاحظة خاصة بملعب النصر")).toBeVisible();
  await firstDrawer.getByPlaceholder("اتقال إيه؟").fill("مسودة لا تخص العميل التالي");
  await page.keyboard.press("Escape");
  await expect(firstDrawer).toHaveCount(0);

  await page.getByRole("button", { name: /كابتن محمود/ }).click();
  const secondDrawer = page.getByRole("dialog", { name: "كابتن محمود" });
  await expect(secondDrawer.getByPlaceholder("اتقال إيه؟")).toHaveValue("");
  await expect(secondDrawer.getByText("ملاحظة خاصة بملعب النصر")).toHaveCount(0);
  await secondDrawer.getByPlaceholder("اتقال إيه؟").fill("متابعة ملعب الأبطال");
  await secondDrawer.getByRole("button", { name: "ملاحظة", exact: true }).click();
  const saved = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path.endsWith(`/contacts/${SECOND_CONTACT_ID}/notes`));
  expect(saved.body).toEqual({ text: "متابعة ملعب الأبطال", kind: 0 });
  await expect(secondDrawer.getByText("متابعة ملعب الأبطال")).toBeVisible();
});

test("the board is split by region: it opens on the biggest one and each tab reads only its contacts", async ({ page, api }) => {
  await page.goto("/admin/crm");

  const tabs = page.getByRole("tablist", { name: "المناطق" });
  await expect(tabs.getByRole("tab", { name: /حلوان/ })).toHaveAttribute("aria-selected", "true");
  await waitForCall(page, api.calls, (c) => c.path.startsWith("/api/v1/admin/crm/contacts?") && c.path.includes(`region=${encodeURIComponent("حلوان")}`));

  await tabs.getByRole("tab", { name: /مايو/ }).click();
  await waitForCall(page, api.calls, (c) => c.path.startsWith("/api/v1/admin/crm/contacts?") && c.path.includes(`region=${encodeURIComponent("مايو")}`));
  await waitForCall(page, api.calls, (c) => c.path.startsWith("/api/v1/admin/crm/summary?") && c.path.includes(`region=${encodeURIComponent("مايو")}`));

  await tabs.getByRole("button", { name: "منطقة جديدة" }).click();
  await page.getByLabel("اسم المنطقة").fill("المعادي");
  await page.getByRole("dialog", { name: "منطقة جديدة" }).getByRole("button", { name: "إضافة" }).click();
  await expect(tabs.getByRole("tab", { name: /المعادي/ })).toHaveAttribute("aria-selected", "true");
  await page.screenshot({ path: "test-results/crm-regions.png", fullPage: true });
});

test("a new contact is added with its phone and follow-up day", async ({ page, api }) => {
  api.on("POST", /^\/api\/v1\/admin\/crm\/contacts$/, () => ({ contact: contact("New"), notes: [] }));

  await page.goto("/admin/crm");
  await page.getByRole("button", { name: "عميل جديد" }).first().click();
  const drawer = page.getByRole("dialog", { name: "عميل جديد" });
  await drawer.getByLabel("الاسم").fill("كابتن أحمد");
  await drawer.getByLabel("رقم الموبايل").fill("01012345678");
  await drawer.getByLabel("نكلمه تاني يوم (اختياري)").fill("2026-11-25");
  await drawer.getByRole("button", { name: "إضافة" }).click();

  const call = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path === "/api/v1/admin/crm/contacts");
  // It goes to the region the board is on.
  expect(call.body).toMatchObject({ name: "كابتن أحمد", phone: "01012345678", region: "حلوان", nextFollowUpAtUtc: "2026-11-25T10:00:00.000Z" });
});

test("pitches outside Malabak where teams played can be added as contacts in one tap", async ({ page, api }) => {
  api.on("GET", /^\/api\/v1\/admin\/crm\/external-venues$/, () => ({
    items: [
      { name: "ملعب مركز شباب حلوان", latitude: 29.8414, longitude: 31.3008, phoneNumber: "01001234567", matchCount: 4, teamCount: 6,
        firstMatchUtc: "2026-11-01T18:00:00Z", lastMatchUtc: "2026-12-05T18:00:00Z", inCrm: false },
      { name: "ملعب النصر", latitude: 30.06, longitude: 31.33, phoneNumber: "01012345678", matchCount: 1, teamCount: 2,
        firstMatchUtc: "2026-11-10T18:00:00Z", lastMatchUtc: "2026-11-10T18:00:00Z", inCrm: true },
    ],
    page: 1, pageSize: 100, total: 2,
  }));
  api.on("POST", /^\/api\/v1\/admin\/crm\/contacts$/, () => ({ contact: contact("New", { source: "ExternalVenue" }), notes: [] }));

  await page.goto("/admin/crm");
  await page.getByRole("button", { name: "ملاعب الفرق" }).click();
  const list = page.getByRole("dialog", { name: "ملاعب الفرق برّه ملعبك" });
  await expect(list.getByText("٤ ماتش · ٦ فريق", { exact: false })).toBeVisible();
  await expect(list.getByText("في المتابعة")).toBeVisible();
  await expect(list.getByRole("link", { name: "الخريطة" }).first()).toHaveAttribute("href", /query=29\.8414,31\.3008/);
  await expect(list.getByRole("button", { name: "أضف للمتابعة" })).toHaveCount(1);
  await page.screenshot({ path: "test-results/crm-external-venues.png" });

  await list.getByRole("button", { name: "أضف للمتابعة" }).click();
  const drawer = page.getByRole("dialog", { name: "عميل جديد" });
  await drawer.getByLabel("الاسم").fill("كابتن محمود");
  await drawer.getByLabel("المنطقة الكبيرة").fill("حلوان");
  await drawer.getByRole("button", { name: "إضافة" }).click();
  const created = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path === "/api/v1/admin/crm/contacts");
  expect(created.body).toMatchObject({ name: "كابتن محمود", phone: "01001234567", venueName: "ملعب مركز شباب حلوان", region: "حلوان", source: 4 });
});
