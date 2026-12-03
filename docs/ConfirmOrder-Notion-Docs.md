# ConfirmOrder — Multi-Tenant SaaS Documentation

> **وصف المشروع:** منصة SaaS بـ **.NET 9** و **SQL Server** لربط متاجر التجارة الإلكترونية (**Shopify / EasyOrder / Custom Websites**) بـ **WhatsApp Cloud API** لتأكيد الأوردرات أوتوماتيك، تسجيل الأوردرات والردود في قاعدة البيانات، وإرجاع التحديثات وسبب الإلغاء لموقع التاجر.

---

## 1. دورة حياة الأوردر (End-to-End Business Flow)

1. عميل يطلب أوردر على موقع التاجر (**Shopify / EasyOrder / Custom**).
2. موقع التاجر يبعت **Webhook (JSON)** على الـ URL الخاص بالتاجر عندنا.
3. السيستم يتحقق من هوية التاجر والـ Signature، يمنع التكرار (**Idempotency**)، ويحفظ الأوردر في **SQL Server** بحالة `Pending`.
4. السيستم يبعت Event على **RabbitMQ** ويرد فوراً على موقع التاجر بـ `200 OK` (عشان الـ Webhook ميعملش Timeout).
5. الـ **Background Worker** يسحب الرسالة من RabbitMQ ويبعت للعميل رسالة واتساب بتحتوي على تفاصيل الأوردر و **3 أزرار تفاعلية**:
   - ✅ **تأكيد الأوردر:** تتحول الحالة لـ `Confirmed`، يتسجل في الداتا بيز، ويتبعت تحديث لموقع التاجر.
   - ❌ **إلغاء الأوردر:** تتحول الحالة لـ `AwaitingCancellationReason`، ويتبعت للعميل رسالة تسأله *"ما سبب الإلغاء؟"*. أول ما العميل يرد، الحالة تبقى `Cancelled`، والسبب يتسجل في الداتا بيز ويتبعت لموقع التاجر كـ **Note**.
   - 📞 **طلب الدعم:** تتحول الحالة لـ `SupportRequested`، يتسجل في الداتا بيز، ويتبعت إشعار لموقع التاجر وللوحة التحكم.

---

## 2. ليه اختارنا التقنيات والمعمارية دي؟ (Architecture Decisions)

| الاختيار | البديل اللي مفضلناهوش | ليه اختارنا ده بالذات؟ |
|---|---|---|
| **.NET 9 Web API** | MVC فقط | قلب المشروع كله **Webhooks و JSON** (مواقع التجار + Meta WhatsApp). الـ Web API أسرع وأخف بدون Session/Cookies overhead، وبيدينا حرية نربط عليه React/Angular أو نضيف مشروع **MVC (`ConfirmOrder.Web`)** للـ Dashboard فوق نفس الـ `BLL`. |
| **3-Tier Architecture** (`API` / `BLL` / `DAL` + `Shared`) | Monolithic Layer واحد | فصل المسؤوليات (Separation of Concerns): لو غيرنا الداتا بيز أو ضفنا واجهة MVC، الـ Business Logic في `BLL` بيفضل شغال زي ما هو بدون تكرار. |
| **Shared DB + `TenantId` + Global Query Filter** | Database لكل عميل | أرخص وأسهل في الصيانة والـ Migrations في بداية الـ SaaS، ومع **EF Core Global Query Filter** مستحيل تاجر يشوف بيانات تاجر تاني. |
| **Meta WhatsApp Cloud API** | بوابات غير رسمية (QR / Baileys) | رسمي ومستقر ومفيش خطر حظر الرقم (No Ban Risk)، وبيدعم **Interactive Buttons** (تأكيد / إلغاء / دعم) رسمياً، وتكلفته في مصر حوالي **$0.0036** للرسالة في الـ Production (ومجاني في التجربة). |
| **RabbitMQ + MassTransit** | إرسال الواتساب جوا الـ Webhook Request | Shopify وباقي المنصات بتشترط رد سريع (< 5 ثواني). RabbitMQ بيفصل استقبال الأوردر عن الإرسال، وبيدينا **Retries** و **Dead-Letter Queue** لو الواتساب API فصل مؤقتاً. |
| **Serilog (Console + File)** | Default Console Logger | بيسجل كل Request وخطأ وحدث بـ **Structured Logging** في ملفات يومية (`logs/confirmorder-.log`) نقدر نرجعلها في أي وقت. |
| **Strategy + Factory Pattern** | `if / else` لكل منصة | كل منصة (`Shopify`, `EasyOrder`, `Custom`) ليها Parser مستقل بيطبق `IOrderWebhookParser`. إضافة منصة جديدة مستقبلاً (زي WooCommerce) بتتم من غير تعديل الكود القديم (**Open/Closed Principle**). |

---

## 3. تفاصيل كل Phase في المشروع

### Phase 1: الأساس وهيكلة قاعدة البيانات (Foundation & DAL) ✅ *مكتملة*
- **الهدف:** بناء الهيكل الأساسي للـ Solution وتصميم قاعدة البيانات المعزولة لكل عميل.
- **الحاجات الأساسية المستخدمة:**
  - **EF Core 9 + SQL Server** مع فصل الـ Entity Configurations في فولدر `ConfirmOrder.DAL/Configurations` لكل جدول (`IEntityTypeConfiguration<T>`).
  - **Global Query Filters** في `AppDbContext` عبر `ITenantEntity` و `ITenantProvider`.
  - **Repository & Unit of Work Pattern** (`IRepository<T>`, `IUnitOfWork`) لعزل التعامل مع SQL Server.
  - **Result Pattern** (`Result`, `Result<T>`) لتوحيد استرجاع النجاح/الفشل في الـ Services.
  - **OrderMessageBuilder**: بناء نص رسالة الواتساب والـ 3 أزرار ورسالة سؤال سبب الإلغاء.
- **الجداول الأساسية:** `Tenants`, `Users`, `TenantIntegrations`, `Orders`, `OrderItems`, `OrderStatusHistories`, `MessageLogs`, `CustomerConversationStates`.

---

### Phase 2: إدارة العملاء، المصادقة، والـ Logging ✅ *مكتملة*
- **الهدف:** تمكين التجار من التسجيل والدخول بأمان، وإدارة ربط متاجرهم، مع تسجيل كل الأحداث والأخطاء.
- **الحاجات الأساسية المستخدمة:**
  - **JWT Bearer Authentication + BCrypt** (`AuthService`, `AuthController`): تسجيل متجر جديد (`Tenant` + `User`) وتوليد Token يحتوي على `tenant_id`.
  - **TenantResolutionMiddleware**: استخراج `tenant_id` من الـ Token في كل Request وتمريره للـ `ITenantProvider` لتفعيل العزل أوتوماتيك.
  - **IntegrationService & IntegrationsController**: توليد `ApiKey` و `WebhookSecret` آمنين لكل متجر، وإرجاع الـ **Webhook URL** الجاهز للنسخ.
  - **AutoMapper (`Mapping/IntegrationMappingProfile.cs`)**: لفصل تحويل الـ Entities إلى DTOs في مكان واحد منظم.
  - **Serilog + ExceptionHandlingMiddleware**: تسجيل كل الـ HTTP Requests والأحداث والأخطاء في Console وفي ملفات يومية.

---

### Phase 3: استقبال Webhooks المواقع وتوحيد البيانات ⏳ *القادمة*
- **الهدف:** استقبال الأوردرات لحظياً من **Shopify** و **EasyOrder** و **Custom Websites** وحفظها بأمان في SQL Server.
- **الحاجات الأساسية والـ Patterns المستخدمة:**
  - **Webhook Security (HMAC-SHA256 / `X-Api-Key`)**: التأكد إن الطلب جاي من موقع التاجر الحقيقي مش مزور.
  - **Strategy + Factory Pattern**:
    - `IOrderWebhookParser` + `IWebhookParserFactory`
    - `ShopifyOrderParser`, `EasyOrderParser`, `CustomOrderParser`
  - **Idempotency Check**: منع تكرار الأوردر لو المنصة بعتت نفس الـ Webhook مرتين (باستخدام Unique Index على `TenantId + PlatformType + ExternalOrderId`).
  - **Phone Normalization**: توحيد صيغة رقم الموبايل (مثلاً `+2010...`) عشان يتطابق مع واتساب.

---

### Phase 4: RabbitMQ وإرسال واستقبال رسائل الواتساب ⏳ *مخططة*
- **الهدف:** تشغيل الـ Messaging Pipeline الكامل وإتمام دورة التأكيد والإلغاء والرد على موقع التاجر.
- **الحاجات الأساسية المستخدمة:**
  - **RabbitMQ + MassTransit**:
    - `OrderCreatedEvent` Publisher (عند حفظ الأوردر).
    - `SendOrderConfirmationConsumer` (يسحب من الـ Queue ويبعت الواتساب مع Retry Policy).
  - **WhatsApp Provider (Strategy + Factory)**:
    - `IWhatsAppProvider`: تنفيذ `MetaWhatsAppProvider` (للإنتاج والـ Test Number المجاني) + `MockWhatsAppProvider` (للتجربة المحلية).
  - **WhatsApp Inbound Webhook**:
    - استقبال ضغطة الزرار (`CONFIRM_ORDER`, `CANCEL_ORDER`, `REQUEST_SUPPORT`) أو رسالة النص (سبب الإلغاء عبر `CustomerConversationStates`).
  - **Store Sync Service (`IStoreSyncProvider`)**:
    - إرسال تحديث الحالة وسبب الإلغاء كـ **Note** لموقع التاجر (Shopify / EasyOrder / Custom Callback URL).

---

### Phase 5: لوحة التحكم (MVC Dashboard) والاختبارات ⏳ *مخططة*
- **الهدف:** توفير واجهة رسومية للتجار والأدمن، وتأكيد جودة الكود.
- **الحاجات الأساسية المستخدمة:**
  - **ASP.NET Core MVC (`ConfirmOrder.Web`)**: شاشات الإحصائيات، جدول الأوردرات + أسباب الإلغاء + سجل الرسائل، طلبات الدعم، وصفحة إعدادات الربط ونسخ الـ Webhook URL.
  - **xUnit + Moq**: Unit Tests للـ Parsers وخدمات التأكيد والإلغاء.
  - **Docker Compose**: لتشغيل SQL Server و RabbitMQ محلياً بأمر واحد.

---

## 4. هيكلة الفولدرات الحالية (Solution Structure)

```text
ConfirmOrder/
├── docs/
│   └── ConfirmOrder-Notion-Docs.md
└── src/
    ├── ConfirmOrder.Shared/
    │   ├── Common/        (Result, ITenantEntity, ITenantProvider)
    │   ├── Constants/     (WhatsAppButtonIds)
    │   ├── DTOs/          (Auth/, Integrations/)
    │   ├── Enums/         (كل Enum في ملف مستقل)
    │   └── Options/       (JwtOptions)
    ├── ConfirmOrder.DAL/
    │   ├── Configurations/ (IEntityTypeConfiguration لكل Entity)
    │   ├── Data/          (AppDbContext + Global Query Filters)
    │   ├── Entities/      (Domain Entities)
    │   └── Repositories/  (IRepository, Repository, IUnitOfWork, UnitOfWork)
    ├── ConfirmOrder.BLL/
    │   ├── Interfaces/    (IAuthService, IIntegrationService)
    │   ├── Mapping/       (IntegrationMappingProfile)
    │   ├── Services/      (AuthService, IntegrationService, TenantProvider)
    │   └── Templates/     (OrderMessageBuilder)
    └── ConfirmOrder.API/
        ├── Controllers/   (AuthController, IntegrationsController)
        ├── Middleware/    (ExceptionHandlingMiddleware, TenantResolutionMiddleware)
        └── logs/          (Rolling daily Serilog files)
```

---

### Phase 6: خطة الرفع والتشغيل للعملاء (Production Deployment Plan) 🚀

1. **تجهيز السيرفر والدومين (Server & Domain):**
   - حجز VPS (مثل Hetzner / DigitalOcean / Azure) عليه Docker & Docker Compose.
   - ربط دومين بشهادة SSL (HTTPS) عبر Nginx أو Cloudflare:
     - `https://api.yourdomain.com` → يشير إلى `ConfirmOrder.API` (بورت `5001`)
     - `https://app.yourdomain.com` → يشير إلى `ConfirmOrder.Web` (بورت `5002`)

2. **تشغيل المنظومة بـ Docker:**
   - تعديل كلمات المرور و `Jwt:SecretKey` و `ApiBaseUrl` في `docker-compose.prod.yml`.
   - تشغيل كل الخدمات (`SQL Server` + `RabbitMQ` + `API` + `Web`) بأمر واحد:
     ```bash
     docker compose -f docker-compose.prod.yml up -d --build
     ```
   - تطبيق الـ Migrations على قاعدة بيانات السيرفر (`Update-Database`).

3. **تفعيل واتساب للعملاء (Meta Cloud API & Embedded Signup):**
   - تسجيل حساب Meta App كـ **Tech Provider** وتفعيل **WhatsApp Embedded Signup**.
   - وضع `MetaAppId` و `MetaAppSecret` و `EmbeddedSignupConfigId` في إعدادات السيرفر.
   - ضبط Webhook Meta الرسمي على: `https://api.yourdomain.com/api/whatsapp/webhook` وتفعيل الاشتراك في `messages`.
   - كده أي تاجر يشترك معاكي يقدر يربط رقم الواتساب بتاعه بضغطة واحدة من صفحة **إعدادات الربط**، وينسخ الـ **Webhook URL** يحطه في متجره (Shopify / EasyOrder / Custom) ويبدأ يستقبل تأكيدات الأوردرات فوراً.

