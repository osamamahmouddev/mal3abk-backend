# طلبات الباك إند لمطابقة الديزاين

> **التاريخ:** 13 ديسمبر 2026 · **المرجع:** [`design-vs-app-audit.md`](design-vs-app-audit.md)
> كل بند هنا حاجة في الديزاين التطبيق مش هيقدر يعملها من غير تغيير في السيرفر. اتأكدت من كل بند في كود `origin/dev`.
> الحاجات اللي السيرفر بيدعمها أصلاً (حجز ساعتين، تذاكر الدعم، EXIF) **مش هنا**، والموبايل بيتعامل معاها.

كل بند لازم يمشي على `SECURITY.md`: الصلاحيات من السيرفر، rate limit، audit، مفيش PII في اللوجز، وعقد الـ OpenAPI يتحدّث.

---

## أولوية عالية

### B1 — نقل الكابتنية بموافقة (بدل النقل الفوري)
**الوضع دلوقتي:** `POST /teams/{id}/captaincy/transfer` بينقل الكابتنية فوراً.
**المطلوب:**
- كيان `CaptaincyOffer`: `TeamId`، `FromPlayerId`، `ToPlayerId`، `Status` (Pending / Accepted / Declined / Cancelled / Expired)، `ExpiresAtUtc` (48 ساعة).
- Endpoints:
  - `POST /teams/{id}/captaincy/offers` ‏`{ toPlayerId }`: الكابتن بس، والعضو لازم يكون عضو نشط.
  - `POST /teams/{id}/captaincy/offers/{offerId}/accept` و `/decline`: العضو المعروض عليه بس.
  - `DELETE /teams/{id}/captaincy/offers/{offerId}`: الكابتن يلغي.
  - العرض المعلّق يظهر في `GET /teams/{id}` (للكابتن والعضو المعني) وفي `GET /me`.
- **القواعد:**
  - عرض واحد معلّق للفريق في نفس الوقت.
  - القبول بينقل الكابتنية في transaction واحدة، وده لازم يتعمل على Postgres مش InMemory.
  - الكابتن القديم يرجع عضو عادي.
  - لو العضو خرج من الفريق، العرض يتلغي.
- **إشعارات:** `team.captaincy_offered`، `team.captaincy_accepted`، `team.captaincy_declined`، ولينك `malabak://team/{id}`.
- الـ endpoint القديم يتقفل للاعبين، أو يتساب للأدمن بس.
- **اختبارات:** القبول المتزامن مرتين، وقبول عرض انتهى، وواحد من بره الفريق.

### B2 — "مين جاي؟" للماتش (RSVP)
- `PUT /matches/{id}/attendance` ‏`{ status: going | notGoing }`: أي عضو نشط في الفريقين، وكل لاعب على فريقه هو بس.
- `GET /matches/{id}` يرجّع لكل فريق `attendance: { going, notGoing, pending, required }` + لستة `{ playerId, firstName, status }` **لأعضاء الفريق نفسه بس**. الفريق التاني يشوف الأرقام من غير الأسماء.
- `required` حسب حجم الملعب (٥ أو ٧ أو ١١).
- يتقفل وقت الكيك أوف.
- إشعار للكابتن لما العدد يكمل أو لما حد يعتذر في آخر ٣ ساعات.

### B3 — سجل التحدي
- `ChallengeDto` يرجّع `history[]`: `{ at, kind (sent | counter_proposed | accepted | declined | cancelled | booking_linked | expired), byTeamId, oldStartUtc?, newStartUtc? }`.
- الأفضل يتسجّل وقت الحدث نفسه (جدول events) بدل ما يتحسب بعدين.

### B4 — تفاصيل كود الدخول الغلط
- `Identity.InvalidOtpCode` يرجّع في الـ ProblemDetails extension: `remainingAttempts: int`.
- دلوقتي العدد موجود جوه نص إنجليزي بس ("You have N attempts remaining")، والتطبيق مش هيعتمد على قراية النص.

---

## أولوية متوسطة

### B5 — دعوات الفريق المعلّقة
- `GET /teams/{id}/invitations?status=pending`: الكابتن والنائب. بيرجّع `{ invitationId, playerFirstName | code, sentAtUtc, expiresAtUtc }`.
- `DELETE /teams/{id}/invitations/{invitationId}`: إلغاء الدعوة، والعضو المدعو يوصله إشعار إنها اتلغت.

### B6 — البحث عن لاعب لدعوته
- `GET /players/search?q=&area=`: حرفين على الأقل، و rate limit ‏(30 في الدقيقة).
- بيرجّع: `{ playerId, firstName, area, positions }` بس. **من غير رقم تليفون أو أي حاجة شخصية.**
- بيستبعد: اللي حاجبين نفسهم، والحسابات الموقوفة، واللي في الفريق أصلاً.
- `POST /teams/{id}/invitations` يقبل `playerId` جنب الكود.

### B7 — إتاحة اسم الفريق
- `GET /teams/name-availability?name=&area=` → `{ available: bool }`، مع rate limit.
- نفس قاعدة التكرار اللي في الإنشاء (حساسية الحروف والمسافات).

### B8 — هوية الفريق: لون وشعار ونوع الملعب المفضل
- `Team.ColorHex` من palette ثابتة يحددها السيرفر: كحلي، أحمر، ذهبي، أخضر، أزرق.
- رفع الشعار: `LogoUrl` موجود، والمطلوب endpoint رفع يمشي على نفس pipeline الميديا (magic bytes، شيل EXIF، تخزين خاص).
- `Team.PreferredFormat`: ٥ أو ٧ أو ١١.

### B9 — فلاتر اكتشاف الفرق
- `GET /teams/discover` يقبل:
  - `activeWithinDays`: لعب أو اتحدّى في آخر N يوم.
  - `nearMyLevel=true`: تقييم قريب من فريقي، في حدود ±150 نقطة.

### ~~B10 — أكتر من ميعاد مقترح في التحدي~~ (اتشال)
- مش مطلوب. الديزاين (شاشة 27) فيه ميعاد واحد بس، زي التطبيق والسيرفر. البند ده كان غلط في المقارنة.

### B11 — الحجز باسم فريق
- `CreateBookingApiRequest` ياخد `teamId?` (لازم المستخدم يكون عضو نشط).
- اسم الفريق يظهر في الحجز للاعب وفي لوحة الملعب.

### B12 — الملعب يقترح تغيير الحجز
- `BookingChangeRequest`: ملعب أو ميعاد جديد، بنفس السعر أو أقل، ومدة صلاحية.
- الملعب يعمله من اللوحة.
- اللاعب: `POST .../accept`، أو `.../decline` = **إلغاء باسترداد كامل**.
- إشعار بلينك للتفاصيل.
- محتاج شاشة في لوحة الملعب كمان.

### B13 — صفة "مغطى" للملعب
- خاصية `IsCovered` على الـ pitch، في لوحة الملعب وفي الـ API.
- `GET /venues/explore` يقبل `covered=true|false`.

---

## أولوية منخفضة

### B14 — حالة "أونلاين" في شات الفرق
- آخر ظهور من اتصال SignalR، ويظهر بس للطرف التاني في نفس شات الفرق.

### B15 — رقم تليفون الملعب في تفاصيل حجز اللاعب
- الديزاين فيه زرار **"كلّم الملعب"** في تفاصيل الحجز (15) لما الإيصال يترفض، و"اتصل بالملعب" في الحجز المؤكد. التطبيق مش قادر يعمله، لأن `PlayerVenueDto(Name, Address, Latitude, Longitude)` مفيهوش تليفون.
- المطلوب: `Phone` في `PlayerVenueDto`، ويرجع **بس** لصاحب الحجز، وبس والحجز لسه مفتوح (PendingDeposit / ProofSubmitted / UnderReview / Rejected / Confirmed). الحجوزات المقفولة ما ترجعش الرقم.
- رقم الملعب الرسمي، مش الرقم الشخصي لحد من الموظفين.

---

## مش محتاجة باك إند (الموبايل هيعملها)

- حجز ساعتين: `CreateBookingApiRequest` و الـ quote بياخدوا `StartUtc` و `EndUtc` أصلاً.
- تذاكر الدعم: `/support/tickets` (فتح، لستة، تفاصيل، رسائل) موجودة.
- رسالة "بنشيل بيانات الموقع من الصورة": `ImageProcessor` بيشيل EXIF فعلاً.
- مواعيد بديلة لما الميعاد يتحجز: من بيانات المواعيد المتاحة نفسها.
