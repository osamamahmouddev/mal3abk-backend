import { expect, test, waitForCall, problem } from "./fixtures";

const teamId = "a7000000-0000-4000-8000-000000000001";
const gameId = "a8000000-0000-4000-8000-000000000001";
const base = `/api/v1/admin/moderation`;
const team = {
  id: teamId, name: "نجوم التقسيمة", city: "القاهرة", governorate: "القاهرة",
  captainName: "عمر", membersCount: 12, matchesPlayed: 0, rating: 1500,
  reportsCount: 0, wins: 0, draws: 0, losses: 0, goalsFor: 0, goalsAgainst: 0,
  pendingJoinRequestsCount: 0, isPublic: false, isSuspended: false,
  members: [], joinRequests: [], reports: [], createdAtUtc: "2026-12-20T12:00:00Z",
};
const initial = {
  id: gameId, teamId, title: "تقسيمة الجمعة", startsAtUtc: "2027-01-01T18:00:00Z",
  responseDeadlineUtc: "2027-01-01T17:00:00Z", playersPerSide: 5, durationMinutes: 60,
  status: 2, version: 4, canCancel: true, location: "ملعب النجوم",
  participants: [
    { playerId: "p1", playerName: "عمر", attendance: 1, side: 1 },
    { playerId: "p2", playerName: "حسن", attendance: null, side: null },
  ],
};

test.beforeEach(async ({ api }) => {
  await api.signInAs("Admin");
  api.on("GET", new RegExp(`^${base}/teams/${teamId}$`), () => team);
});

test("internal games show private attendance and cancel with the current version and audit reason", async ({ page, api }) => {
  let game = { ...initial, cancellationReason: null as string | null };
  api.on("GET", new RegExp(`^${base}/teams/${teamId}/internal-games$`), () => ({ items: [game], page: 1, pageSize: 20, totalCount: 1 }));
  api.on("GET", new RegExp(`^${base}/internal-games/${gameId}$`), () => game);
  api.on("POST", new RegExp(`^${base}/internal-games/${gameId}/cancel$`), (_, __, call) => {
    game = { ...game, status: 4, version: 5, canCancel: false, cancellationReason: (call.body as { reason: string }).reason };
    return game;
  });
  await page.goto(`/admin/teams/${teamId}`);
  await page.getByRole("tab", { name: "التقسيمات الداخلية", exact: true }).click();
  await page.getByRole("button", { name: "عرض التفاصيل", exact: true }).click();
  await expect(page.getByText("حسن", { exact: true })).toBeVisible();
  await expect(page.getByText("لم يرد · غير موزع", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "إلغاء التقسيمة", exact: true }).click();
  await page.getByLabel("السبب (بيتسجل في سجل التدقيق)").fill("طلب الكابتن بسبب الأمطار");
  await page.getByRole("dialog").getByRole("button", { name: "إلغاء التقسيمة", exact: true }).click();
  const call = await waitForCall(page, api.calls, (c) => c.method === "POST" && c.path === `${base}/internal-games/${gameId}/cancel`);
  expect(call.body).toEqual({ version: 4, reason: "طلب الكابتن بسبب الأمطار" });
  await expect(page.getByText("تم إلغاء التقسيمة.", { exact: true })).toBeVisible();
  await expect(page.getByRole("button", { name: "إلغاء التقسيمة", exact: true })).toHaveCount(0);
  await expect(page.getByText("طلب الكابتن بسبب الأمطار", { exact: false })).toBeVisible();
  await page.screenshot({ path: `test-results/internal-games-${test.info().project.name}.png`, fullPage: true });
});

test("internal games handle an empty team list", async ({ page, api }) => {
  api.on("GET", new RegExp(`^${base}/teams/${teamId}/internal-games$`), () => ({ items: [], page: 1, pageSize: 20, totalCount: 0 }));
  await page.goto(`/admin/teams/${teamId}`);
  await page.getByRole("tab", { name: "التقسيمات الداخلية", exact: true }).click();
  await expect(page.getByText("مفيش تقسيمات داخلية للفريق.", { exact: true })).toBeVisible();
});

test("a stale cancellation reloads the game without overwriting newer data", async ({ page, api }) => {
  let game = { ...initial };
  api.on("GET", new RegExp(`^${base}/teams/${teamId}/internal-games$`), () => ({ items: [game], page: 1, pageSize: 20, totalCount: 1 }));
  api.on("GET", new RegExp(`^${base}/internal-games/${gameId}$`), () => game);
  api.on("POST", new RegExp(`^${base}/internal-games/${gameId}/cancel$`), (route) => {
    game = { ...game, version: 5, title: "تقسيمة اتعدلت" };
    return problem(route, 409, "التقسيمة اتغيرت، راجع التفاصيل.");
  });
  await page.goto(`/admin/teams/${teamId}`);
  await page.getByRole("tab", { name: "التقسيمات الداخلية", exact: true }).click();
  await page.getByRole("button", { name: "عرض التفاصيل", exact: true }).click();
  await page.getByRole("button", { name: "إلغاء التقسيمة", exact: true }).click();
  await page.getByLabel("السبب (بيتسجل في سجل التدقيق)").fill("الطقس غير مناسب");
  await page.getByRole("dialog").getByRole("button", { name: "إلغاء التقسيمة", exact: true }).click();
  await expect(page.getByText("تقسيمة اتعدلت", { exact: true }).first()).toBeVisible();
  await expect(page.getByRole("button", { name: "إلغاء التقسيمة", exact: true })).toBeVisible();
  expect(api.calls.filter((c) => c.method === "POST" && c.path.endsWith("/cancel"))).toHaveLength(1);
});
