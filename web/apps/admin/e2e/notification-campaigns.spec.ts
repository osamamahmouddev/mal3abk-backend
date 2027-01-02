import { expect, test, waitForCall, problem } from "./fixtures";
const id = "d1000000-0000-4000-8000-000000000001";
const messageId = "d2000000-0000-4000-8000-000000000001";
const base = "/api/v1/admin/notification-campaigns";
const initial = {
    id,
    name: "رسالة ملعبك اليومية",
    frequency: 2,
    minuteOfDay: 1140,
    weekDay: 0,
    onceAtUtc: null,
    nextDueAtUtc: "2027-01-01T17:00:00Z",
    enabled: true,
    version: 1,
    messages: [
        {
            id: messageId,
            titleAr: "مين جاي؟",
            bodyAr: "نظّم تقسيمتك",
            titleEn: "Who's joining?",
            bodyEn: "Plan your game",
            destination: 2,
        },
    ],
};

test.beforeEach(async ({ api }) => {
    await api.signInAs("Admin");
    api.on("GET", /^\/api\/v1\/admin\/navigation$/, () => [
        {
            key: "notification-campaigns",
            path: "/notification-campaigns",
            permission: "admin.settings.manage",
        },
    ]);
    api.on("GET", new RegExp(`^${base}/${id}/runs$`), () => ({
        items: [],
        page: 1,
        pageSize: 20,
        totalCount: 0,
    }));
});

test("admin edits daily Cairo time and copy, then sends once with a stable request id", async ({
    page,
    api,
}) => {
    let campaign = structuredClone(initial);
    api.on("GET", new RegExp(`^${base}$`), () => ({
        items: [campaign],
        page: 1,
        pageSize: 20,
        totalCount: 1,
    }));
    api.on(
        "PUT",
        new RegExp(`^${base}/${id}$`),
        (_, __, call) =>
            (campaign = {
                ...campaign,
                ...(call.body as object),
                version: campaign.version + 1,
            }),
    );
    api.on(
        "PUT",
        new RegExp(`^${base}/${id}/messages/${messageId}$`),
        (_, __, call) => {
            campaign = {
                ...campaign,
                version: campaign.version + 1,
                messages: [
                    { ...campaign.messages[0], ...(call.body as object) },
                ],
            };
            return campaign;
        },
    );
    api.on("POST", new RegExp(`^${base}/${id}/send-now$`), () => ({
        id: "run1",
        campaignId: id,
        messageId,
    }));
    await page.goto("/admin/notification-campaigns");
    await page.getByRole("button", { name: /رسالة ملعبك اليومية/ }).click();
    await page.getByLabel("الساعة بتوقيت القاهرة").fill("20:30");
    await page
        .getByRole("button", { name: "حفظ", exact: true })
        .first()
        .click();
    const schedule = await waitForCall(
        page,
        api.calls,
        (c) => c.method === "PUT" && c.path === `${base}/${id}`,
    );
    expect(schedule.body).toMatchObject({
        minuteOfDay: 1230,
        frequency: 2,
        version: 1,
    });
    await page.getByRole("button", { name: "تعديل", exact: true }).click();
    await page.getByLabel("النص بالعربية").fill("التقسيمة جاهزة، أكّد حضورك.");
    await page.getByRole("button", { name: "حفظ", exact: true }).last().click();
    const copy = await waitForCall(
        page,
        api.calls,
        (c) => c.method === "PUT" && c.path.endsWith(`/messages/${messageId}`),
    );
    expect(copy.body).toMatchObject({
        bodyAr: "التقسيمة جاهزة، أكّد حضورك.",
        version: 2,
    });
    await expect(
        page.getByText("التقسيمة جاهزة، أكّد حضورك.", { exact: true }).first(),
    ).toBeVisible();
    await page.getByRole("button", { name: "إرسال الآن", exact: true }).click();
    await page
        .getByRole("dialog")
        .getByRole("button", { name: "تأكيد", exact: true })
        .click();
    const send = await waitForCall(
        page,
        api.calls,
        (c) => c.method === "POST" && c.path.endsWith("/send-now"),
    );
    expect(send.body).toMatchObject({ version: 3, messageId });
    expect((send.body as { requestId: string }).requestId).toMatch(
        /^[0-9a-f-]{36}$/i,
    );
    expect(
        api.calls.filter(
            (c) => c.method === "POST" && c.path.endsWith("/send-now"),
        ),
    ).toHaveLength(1);
    await expect(
        page.getByText(
            "اتضاف طلب الإرسال للطابور. راجع سجل الإرسال لمعرفة النتائج.",
        ),
    ).toBeVisible();
    await page.screenshot({
        path: `test-results/campaigns-${test.info().project.name}.png`,
        fullPage: true,
    });
});

test("admin pauses and deletes a message without deleting send history", async ({
    page,
    api,
}) => {
    let campaign = structuredClone(initial);
    api.on("GET", new RegExp(`^${base}$`), () => ({
        items: [campaign],
        page: 1,
        pageSize: 20,
        totalCount: 1,
    }));
    api.on(
        "POST",
        new RegExp(`^${base}/${id}/pause$`),
        () => (campaign = { ...campaign, enabled: false, version: 2 }),
    );
    api.on(
        "DELETE",
        new RegExp(`^${base}/${id}/messages/${messageId}$`),
        () => (campaign = { ...campaign, messages: [], version: 3 }),
    );
    await page.goto("/admin/notification-campaigns");
    await page.getByRole("button", { name: /رسالة ملعبك اليومية/ }).click();
    await page.getByRole("button", { name: "إيقاف", exact: true }).click();
    await expect(
        page.getByRole("checkbox", { name: "تفعيل الإرسال التلقائي" }),
    ).not.toBeChecked();
    await page.getByRole("button", { name: "حذف", exact: true }).last().click();
    await page
        .getByRole("dialog")
        .getByRole("button", { name: "تأكيد", exact: true })
        .click();
    const deletion = await waitForCall(
        page,
        api.calls,
        (c) => c.method === "DELETE",
    );
    expect(deletion.path).toBe(`${base}/${id}/messages/${messageId}?expectedVersion=2`);
    await expect(
        page.getByText("أضف رسالة أولًا ثم فعّل الحملة أو أرسلها فورًا."),
    ).toBeVisible();
    await expect(
        page.getByRole("heading", { name: "سجل الإرسال" }),
    ).toBeVisible();
});

test("a stale edit is reported and refreshed, and empty campaigns can be created paused", async ({
    page,
    api,
}) => {
    api.on("GET", new RegExp(`^${base}$`), () => ({
        items: [initial],
        page: 1,
        pageSize: 20,
        totalCount: 1,
    }));
    api.on("PUT", new RegExp(`^${base}/${id}$`), (route) =>
        problem(route, 409, "الحملة اتغيرت، حدّث الصفحة."),
    );
    api.on("POST", new RegExp(`^${base}$`), (_, __, call) => ({
        ...initial,
        ...(call.body as object),
        id: "new-campaign",
        messages: [],
    }));
    await page.goto("/admin/notification-campaigns");
    await page.getByRole("button", { name: /رسالة ملعبك اليومية/ }).click();
    await page
        .getByRole("button", { name: "حفظ", exact: true })
        .first()
        .click();
    await expect(page.getByText("الحملة اتغيرت، حدّث الصفحة.")).toBeVisible();
    await page.getByRole("button", { name: "حملة جديدة", exact: true }).click();
    await page.getByLabel("اسم الحملة").fill("حملة جديدة للاختبار");
    await page.getByRole("button", { name: "حفظ", exact: true }).click();
    const create = await waitForCall(
        page,
        api.calls,
        (c) => c.method === "POST" && c.path === base,
    );
    expect(create.body).toMatchObject({
        name: "حملة جديدة للاختبار",
        enabled: false,
        frequency: 2,
    });
});
