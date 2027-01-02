# تقرير مطابقة الديزاين بالتطبيق — 13 ديسمبر 2026

## النطاق

- المرجع: Artifact **ملعبك — MVP** وفيه 52 Artboard لتطبيق اللاعب.
- التطبيق: `Mal3abk-mobile`.
- الباك إند: `mal3abk-backend`.
- لوحة الأدمن ولوحة الملعب خارج مطابقة واجهات اللاعب، لكن تم تسجيل الـ APIs التي تعتمد عليها الواجهات.
- لم يتم تنفيذ deploy أو merge أو commit في هذه الجولة.

المقارنة تمت بمطابقة الـ Artboards مع الـ routes والشاشات والـ Cubits والـ API contracts الموجودة في الكود، ثم فحص الحالات الأساسية: loading، empty، error، success، pagination، permission، deep link، وانتهاء الحالة.

## النتيجة المختصرة

| المحور | النتيجة |
|---|---|
| نظام الواجهة | الـ tokens والمكونات العامة متسقة: IBM Plex Sans Arabic، الكروت، الظلال، الهيدر، bottom navigation، والأزرار الأساسية. |
| التغطية | أغلب الـ 52 شاشة لها route أو flow مقابل في التطبيق؛ الفروقات الأكبر في سلوك بعض الحالات وليست في وجود الشاشة فقط. |
| ما تم إصلاحه الآن | فلو تذاكر الدعم كاملًا: القائمة، تذكرة جديدة، thread، الرد، الحالات، pagination، وفتح التذكرة من إشعار/deep link. |
| أكبر فجوة متبقية | لا توجد فجوة وظيفية من القائمة المراجعة؛ المتبقي مراجعة بصرية على أجهزة حقيقية وبيانات staging. |
| التحقق | `flutter analyze` ناجح، اختبارات mobile الخاصة بالفرق والدعم ناجحة، وbackend build/domain/OpenAPI contract ناجحة. |

## مقارنة الصفحات صفحةً صفحة

الحالة: ✅ موجودة ومطابقة وظيفيًا، ◐ موجودة لكن بها فرق أو اعتماد ناقص، ⚠ غير مكتملة أو لا يوجد لها مقابل مباشر.

| # | Artboard في التصميم | الحالة | الملاحظات |
|---:|---|:---:|---|
| 01 | Welcome | ✅ | موجودة مع حالات الدخول والانتقال. |
| 02 | Login & OTP | ◐ | الفلو يعمل؛ التطبيق يستخدم WhatsApp و6 أرقام. عدّاد المحاولات الباقية يحتاج عقدًا أوضح. |
| 03 | Profile setup | ✅ | route وvalidation موجودان. |
| 04 | Location | ◐ | صلاحيات الموقع والاختيار اليدوي موجودان؛ ترتيب onboarding مختلف عمدًا. |
| 04b | Notifications permission | ✅ | حالات المتابعة/التخطي مربوطة بصلاحيات النظام. |
| 05 | Home | ◐ | الشاشة الفعلية أوسع من التصميم القديم: featured، recently viewed، وكل مصر/قريب منك. حالات loading/empty/offline موجودة. |
| 06 | Explore list | ✅ | القائمة، الفلاتر، empty/error/loading موجودة. |
| 07 | Explore map | ◐ | البحث يتحدث مع تحرك الخريطة بدل زر منفصل في التصميم القديم. |
| 08 | Filters & sort | ✅ | الفلاتر الأساسية، ومنها مغطى/مفتوح، مربوطة ببيانات الملعب وتغيّر نتائج الـ explore فعليًا. |
| 09 | Venue profile | ✅ | التفاصيل، المفضلة، الصور، الملاعب والمواعيد موجودة. |
| 10 | Pitch & time | ✅ | اختيار الملعب والمواعيد والتعارضات موجود. |
| 11 | Favorites | ✅ | القائمة والتحديث والحالات موجودة. |
| 09b | Venue reviews | ✅ | عرض التقييم وإرسال التقييم بعد اللعب موجود. |
| 12 | Booking review | ◐ | المراجعة والدفع والعربون موجودة؛ اختيار الحجز باسم فريق ليس مكتملًا. |
| 13 | Deposit instructions | ✅ | تفاصيل العربون وطرق الدفع والإلغاء موجودة. |
| 14 | Upload proof → submitted | ◐ | الرفع والتعامل مع EXIF موجودان؛ نسبة التقدم والخط الزمني التفصيلي تحتاج مراجعة نهائية على الجهاز. |
| 15 | Proof rejected → resubmit | ✅ | إعادة الرفع وحالة الرفض موجودة. |
| 16 | My bookings | ✅ | القائمة والـ pagination والحالات موجودة. |
| 17 | Booking details | ✅ | التفاصيل والإلغاء والـ realtime invalidation موجودة. |
| 18 | Cancel booking | ✅ | التأكيد، السبب، والاسترداد حسب الحالة موجود. |
| 18b | Rate the pitch | ✅ | التقييم بعد اللعب موجود. |
| 19 | My teams & discover | ◐ | فرقي واكتشف والبحث موجودان؛ بعض فلاتر النشاط/المستوى تحتاج دعمًا من السيرفر. |
| 20 | Team profile | ✅ | الأعضاء، الإحصاءات، المباريات، التحدي والانضمام موجودة. |
| 21 | Create team | ◐ | الإنشاء يعمل وفحص الاسم لحظيًا حسب المدينة اتضاف؛ شعار/لون/نوع الملعب المفضل ما زالت خارج العقد الحالي. |
| 22 | Invite players | ✅ | كود الدعوة، البحث بالاسم، دعوة اللاعب المحدد، قائمة pending، ومدة الانتهاء والإلغاء موجودة. |
| 23 | Join team by code | ✅ | preview ثم قبول الانضمام مع الصلاحيات وحالات الخطأ موجود. |
| 24 | Manage members | ✅ | الموافقة/الرفض/الحذف والأدوار موجودة، مع عرض وإلغاء الدعوات المعلقة للكابتن/نائب الكابتن. |
| 25 | Rankings | ✅ | الترتيب والإحصاءات والـ pagination موجودة. |
| 25b | Captaincy offer receiver | ✅ | عرض كابتنية لمدة 48 ساعة، قبول/رفض/إلغاء، transaction تمنع النقل قبل القبول، notification، وحالة انتظار متحركة داخل dashboard. |
| 25c | Leave team | ✅ | الخروج، ومنع خروج الكابتن قبل النقل، وحالة إغلاق الفريق موجودة. |
| 26 | Challenge a team | ✅ | البحث، التحقق من التوفر، وإرسال التحدي موجود. |
| 27 | Challenge received | ◐ | حالة التحدي وإشعاراته موجودة، لكن لا توجد شاشة منفصلة لكل variation في التصميم. |
| 28 | Challenge details | ✅ | القبول/الرفض/اقتراح موعد/الإلغاء مع سجل زمني فعلي للأحداث، الوقت، والفريق المنفذ موجود. |
| 29 | Match details | ✅ | timeline وحجز الملعب والنتيجة وRSVP “مين جاي؟” موجودة؛ الحضور يعرض الحالات الثلاث، العدد، أسماء/صور اللاعبين، ويمنع التعديل بعد البداية. |
| 29b | Pitch booking deadline | ✅ | deadline والتحذير وانتهاء الموعد والإلغاء عند عدم الحجز موجودة. |
| 29c | Chat with other team | ✅ | direct team room، الرسائل، realtime، الحظر والـ moderation، وpresence online/offline المتحرك موجودة. |
| 30 | Submit/confirm result | ✅ | الإدخال، التأكيد، الاعتراض، وحالات النتيجة موجودة. |
| 31 | My profile + edit | ✅ | التعديل وملاحظة الخصوصية موجودان. |
| 32 | Notifications | ✅ | القائمة، unread count، mark read، deep links، وpush states موجودة. |
| 33 | Notification detail | ✅ | إشعارات الحجز/تغيير الموعد تفتح تفاصيل المباراة مع الإجراء الصحيح للحجز أو اقتراح ميعاد بديل، وحالات الانتهاء تمنع الإجراء غير الصالح. |
| 34 | Settings | ✅ | الإعدادات، الإشعارات، الأجهزة، تغيير الهاتف والدعم مربوطة. |
| 35 | Help & support | ✅ | الأسئلة الشائعة مع زر تذاكر الدعم موجودة. |
| 35b | Support tickets | ✅ | أُضيفت القائمة، إنشاء تذكرة، thread، الرد، الحالات، pagination، loading/empty/error، وdeep link. |
| 36 | Global & team chat | ✅ | الشات العام وشات الفريق والإعدادات، reactions، mentions، reply، mute، reports، وpagination موجودة. |
| 37 | Tactical board | ✅ | التشكيل، السحب، الحفظ، وفتح كارت اللاعب موجودة. |
| 38 | Change phone | ✅ | بدء التغيير، تحقق الرقم القديم والجديد، والاسترجاع موجود. |
| 39 | Signed-in devices | ✅ | العرض وتسجيل الخروج من جلسة/كل الجلسات موجودان. |
| 40 | Public player profile | ✅ | الكارت العام وصور اللاعب ومشاركاته موجودة. |
| 00 | Splash/force update/maintenance | ◐ | splash وforce update موجودان؛ maintenance يحتاج تحققًا يدويًا على build production. |
| 26b | Pick a pitch | ✅ | اختيار ملعب التحدي وملعب خارجي موجودان. |
| 30b | Team challenges filter | ✅ | صفحة كل تحديات الفريق والفلاتر موجودة. |
| 09c | Venue photos fullscreen | ✅ | معرض الصور full-screen موجود. |

## ما تم تغييره في هذه الجولة

### الموبايل

- إضافة فلو نقل الكابتنية بالموافقة:
  - Retrofit/API/repository للمسارات الجديدة.
  - عرض pending داخل dashboard مع حالات المرسل والمستلم.
  - animation للعرض، وaccept/decline/cancel actions.
  - تحديث mocks والاختبارات حتى لا يكسر جلب الـ dashboard.
- إضافة RSVP للحضور داخل تفاصيل المباراة:
  - كارت “مين جاي؟” بثلاث حالات: جاي، ممكن، مش جاي، مع counters وقائمة اللاعبين.
  - skeleton/retry/error states، وحفظ الاختيار مع `AnimatedSwitcher` و`AnimatedSize`.
  - عرض الصور أو initials fallback، ومنع تعديل الحالة بعد بداية المباراة من الباك إند.
- إضافة feature كاملة للدعم تحت `lib/features/support/`:
  - قائمة التذاكر مع pull-to-refresh وpagination.
  - إنشاء تذكرة بالتصنيف والموضوع والرسالة.
  - thread لعرض المحادثة والرد والحالة المغلقة.
  - Cubit/repository/API models وhandling موحد للأخطاء.
- إضافة routes:
  - `/support/tickets`
  - `/support/tickets/new`
  - `/support/tickets/thread`
- ربط deep link `malabak://support/tickets/{id}` بالـ thread.
- إضافة زر تذاكر الدعم داخل شاشة المساعدة.
- إضافة النصوص العربية والإنجليزية.
- تسجيل الـ API/repository/Cubit في service locator.
- إضافة اختبارات للـ Cubit والـ deep link.

### الباك إند

- إضافة `CaptaincyOffer` وmigration وقيود الفهارس لمنع أكثر من عرض pending للفريق.
- إضافة endpoints للإنشاء، القراءة، الرد، والإلغاء.
- النقل الفعلي للكابتنية يحدث داخل نفس transaction بعد قبول المستلم فقط.
- إضافة notifications للعرض والقبول والرفض وdeep link للفريق.
- إضافة اختبارات domain لدورة حياة العرض.
- إضافة `MatchAttendance` وmigration وفهرس unique لكل لاعب داخل المباراة.
- إضافة GET/PUT attendance مع التحقق من عضوية أحد الفريقين، منع التعديل بعد البداية، وإرجاع counts و`myStatus`.
- إضافة `ChallengeEvent` وmigration لتسجيل إرسال التحدي، اقتراح الميعاد، القبول، الرفض، والإلغاء.
- إضافة endpoint history محمي للكابتنين، مع fallback للأحداث القديمة قبل إنشاء جدول السجل.
- إضافة فحص اسم الفريق لحظيًا حسب المدينة:
  - endpoint محمي، result واضح متاح/مستخدم.
  - debounce في الموبايل ورسالة inline بنفس لغة الشاشة قبل الإرسال.
- إضافة بحث اللاعبين المسجلين من شاشة دعوة الفريق:
  - endpoint privacy-safe يبحث بالاسم ويعيد الاسم/الصورة/المدينة فقط.
  - كارت بحث متحرك واختيار لاعب وإرسال دعوة مرتبطة بمعرّفه.
- تحويل دعوات اللاعبين المحددة إلى سجل pending دائم:
  - كيان `TeamInvitation` بحالات Pending/Accepted/Cancelled/Expired وmigration وفهارس تمنع التكرار.
  - endpoints للقائمة والإلغاء، والتحقق من أن كود الدعوة لا يقبل إلا اللاعب المستهدف.
  - كارت pending في شاشة الدعوات يعرض الاسم والصورة وموعد الانتهاء مع skeleton/error/retry وanimation للإلغاء.
- إضافة presence للشات الخاص بين الفرق:
  - snapshot عند دخول الغرفة، online/offline عند الدخول والخروج، وتنظيف عند انقطاع SignalR.
  - نقطة presence متحركة في هيدر المحادثة بدون تخزين الحالة المؤقتة.
- إضافة metadata صريحة للملعب المغطى:
  - `Pitch.IsCovered` في لوحة الملعب والـ public pitch details.
  - فلتر `covered=true|false` في explore/map، موصول بواجهة الفلاتر العربية والإنجليزية.

لم أضف كودًا جديدًا للدعم في هذه الجولة لأن الباك إند كان يحتوي بالفعل على العقد المطلوب:

- `SupportEndpoints` للقائمة والفتح والتفاصيل والرد.
- `SupportTicketService` للحالات والرسائل.
- migration الخاصة بتذاكر الدعم.
- إشعارات الرد والحل مع deep link.

بالتالي التغيير كان توصيل الموبايل بعقد موجود، وليس تكرار منطق في السيرفر.

## فجوات الباك إند المتبقية

هذه تغييرات لازمة حتى تطابق بعض صفحات التصميم فعليًا:

| الأولوية | الفجوة | أثرها |
|---|---|---|
| P1 | RSVP visibility for non-members | حاليًا endpoint الحضور مقصور على لاعبي الفريقين؛ يحتاج قرارًا واضحًا لو التصميم يريد ملخصًا عامًا. |
| P2 | pending invitations/search player | مكتمل: سجل دائم، صلاحية، قبول مقيّد بالمستهدف، قائمة، وإلغاء. |
| P2 | booking change request من الإشعار | مكتمل على مستوى عقد المباراة: فتح التفاصيل يوجّه للحجز/اقتراح ميعاد بديل، مع حماية الحالات المنتهية. |
| P3 | covered pitch metadata | مكتمل: الحقل، migration، لوحة الملعب، public details، وexplore/map filter. |

## التحقق

تم تشغيل:

```text
fvm flutter analyze                                      ✅ No issues found
fvm flutter test test/features/teams/domain/use_cases/team_dashboard_and_leaderboard_use_cases_test.dart \
  test/features/teams/presentation/cubit/team_membership_cubits_test.dart \
  test/features/support                                  ✅ All passed (94 tests)
```

تم كذلك تشغيل:

```text
docker dotnet build Malabak.Api                         ✅ 0 warnings / 0 errors
CaptaincyOfferTests                                     ✅ 5 passed
MatchAttendanceTests                                    ✅ 2 passed
Challenge history route                                  ✅ OpenAPI covered
OpenApiContractIntegrationTests                         ✅ 1 passed
pnpm --filter @malabak/api-client generate              ✅ schema synced
fvm flutter test test/features/matches/match_attendance_test.dart ✅ 2 passed
Team name availability endpoint                      ✅ OpenAPI + mobile analyzer
Player search endpoint                                ✅ OpenAPI + backend build + mobile analyzer
Team direct-chat presence                             ✅ backend build + mobile analyzer
Targeted team invitations                             ✅ backend build + OpenAPI + mobile analyzer
Covered pitch filter                                  ✅ backend build + OpenAPI + mobile analyzer
```

محاولة OpenAPI الأولى داخل حاوية بلا Docker socket فشلت قبل الاختبار بسبب Testcontainers؛ أُعيد تشغيلها مع socket الخاص بالاختبار ونجحت، وتم تحديث `docs/openapi/v1.json` وعميل الويب.

## حالة التسليم

- لا يوجد deploy.
- لا يوجد merge.
- لا يوجد commit.
- التغييرات الحالية ما زالت في working tree على فرعي العمل الموجودين.
- لا يوجد deploy أو merge أو commit في هذه الجولة؛ التغييرات جاهزة للمراجعة والاختبار على staging قبل النشر.
