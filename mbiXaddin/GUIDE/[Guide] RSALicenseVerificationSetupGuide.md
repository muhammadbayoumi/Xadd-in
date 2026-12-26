# 🔐 RSA License Verification Setup Guide

## نظرة عامة
هذا الدليل يشرح كيفية الانتقال من نظام HMAC (غير آمن — API_SECRET مكشوف) إلى نظام RSA (آمن — فقط Public key في الـ DLL).

---

## الجزء 1: توليد زوج المفاتيح (مرة واحدة فقط)

> ⚠️ **ملاحظة حرجة قبل البدء**:
> Apps Script **لا يقبل** Private Key بصيغة PKCS#1 (التي تبدأ بـ `-----BEGIN RSA PRIVATE KEY-----`).
> الصيغة المطلوبة هي **PKCS#8** (تبدأ بـ `-----BEGIN PRIVATE KEY-----` بدون كلمة RSA).
> كل الطرق أدناه تنتج PKCS#8 مباشرة أو تشرح التحويل.

### الطريقة 1: OpenSSL (موصى بها)

**Windows (PowerShell):**
```powershell
# توليد Private Key بصيغة PKCS#8 مباشرة (يقبلها Apps Script)
openssl genpkey -algorithm RSA -out private_key.pem -pkeyopt rsa_keygen_bits:2048

# استخراج Public Key
openssl rsa -in private_key.pem -pubout -out public_key.pem

# عرض المحتوى
cat private_key.pem
cat public_key.pem
```

**Linux/Mac:**
```bash
openssl genpkey -algorithm RSA -out private_key.pem -pkeyopt rsa_keygen_bits:2048
openssl rsa -in private_key.pem -pubout -out public_key.pem
cat private_key.pem
cat public_key.pem
```

> 💡 **ملاحظة**: الأمر القديم `openssl genrsa` ينتج PKCS#1 وسيحتاج تحويلاً.
> استخدم `openssl genpkey` بدلاً منه — ينتج PKCS#8 مباشرة.

### الطريقة 2: موقع ويب موثوق (بديل إذا OpenSSL غير متاح)

اذهب إلى: https://cryptotools.net/rsagen
- اختر: **RSA Key Length: 2048 bits**
- اضغط "Generate"
- انسخ **Private Key** (PEM format) و **Public Key** (PEM format)

⚠️ **تحذير أمني**: لا تستخدم مفاتيح من مواقع مشبوهة — Private key يحدد أمان نظامك بالكامل.

### الطريقة 3: تحويل مفتاح PKCS#1 موجود إلى PKCS#8

إذا عندك بالفعل Private key بصيغة PKCS#1 (يبدأ بـ `-----BEGIN RSA PRIVATE KEY-----`) — مثلاً من `openssl genrsa` أو أداة قديمة — يجب تحويله قبل استخدامه في Apps Script.

#### الخيار أ: OpenSSL (الأفضل — محلي وآمن)

```bash
openssl pkcs8 -topk8 -in private_pkcs1.pem -out private_pkcs8.pem -nocrypt
```

النتيجة: ملف `private_pkcs8.pem` جاهز للاستخدام.

#### الخيار ب: أداة ويب (بديل عند عدم توفر OpenSSL)

اذهب إلى: https://8gwifi.org/PemParserFunctions.jsp

1. الصق الـ PKCS#1 Private key في المربع
2. اختر العملية: **PKCS#1 to PKCS#8**
3. اضغط **Submit**
4. انسخ الناتج — سيبدأ بـ `-----BEGIN PRIVATE KEY-----` (بدون كلمة RSA)

⚠️ **تحذير أمني**: أي موقع ويب يرى مفتاحك الخاص **يُعتبر مُسرَّباً**. استخدم هذه الطريقة فقط:
- للاختبار وليس للإنتاج، **أو**
- بعد توليد زوج جديد ستستخدمه بالفعل (ليس زوج قديم حساس)

---

## التحقق من صحة تنسيق المفتاح

قبل لصق الـ Private key في Apps Script، **تأكد** أنه يبدأ بـ:
- ✅ `-----BEGIN PRIVATE KEY-----` ← PKCS#8 (مقبول)
- ❌ `-----BEGIN RSA PRIVATE KEY-----` ← PKCS#1 (يحتاج تحويل — راجع الطريقة 3)

---

## الجزء 2: تخزين Private Key في Apps Script

1. افتح مشروع Apps Script
2. من القائمة: **Project Settings** (⚙️)
3. انزل لقسم **Script Properties**
4. اضغط **Add script property**:
   - **Property**: `RSA_PRIVATE_KEY`
   - **Value**: الصق محتوى `private_key.pem` بالكامل (بما في ذلك `-----BEGIN RSA PRIVATE KEY-----` و `-----END RSA PRIVATE KEY-----`)
5. اضغط **Save script properties**

**مثال على القيمة:**
```
-----BEGIN RSA PRIVATE KEY-----
MIIEpAIBAAKCAQEAvX7...
...الكثير من السطور...
...AKCAQEAvX7==
-----END RSA PRIVATE KEY-----
```

---

## الجزء 3: تضمين Public Key في C#

افتح `LicenseSignature.cs` (في `mbiXaddin/Infrastructure/Security`) وابحث عن الثابت `PublicKeyPem` واستبدل محتواه بمحتوى `public_key.pem`:

```csharp
public const string PublicKeyPem = @"-----BEGIN PUBLIC KEY-----
MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAvX7...
...الكثير من السطور...
...AQIDAQAB
-----END PUBLIC KEY-----";
```

⚠️ **ملاحظة**: تأكد من الحفاظ على تنسيق PEM الأصلي بما فيه الأسطر الفاصلة.

بعد اللصق شغّل `Licensing.Tests`. الاختبار `The_embedded_licence_key_is_a_2048_bit_rsa_public_key` يرفض نصًا لا يُقرأ مفتاحًا عامًا من نوع RSA بطول 2048 بت. والاختبار `The_embedded_licence_key_is_the_one_whose_fingerprint_is_pinned` يفشل حتى تضع فيه بصمة المفتاح الجديد (SHA-256)، ورسالة فشله تطبعها. ولا يعرف أيٌّ منهما إن كان المفتاح يطابق المفتاح الخاص على الخادم.

---

## الجزء 4: اختبار التكامل

### اختبار 1: التحقق من توليد التوقيع في Apps Script

أضف هذه الدالة مؤقتاً في Apps Script واضغط Run:

```javascript
function testRsaSigning() {
  const privateKey = PropertiesService.getScriptProperties()
                      .getProperty("RSA_PRIVATE_KEY");
  if (!privateKey) {
    Logger.log("❌ RSA_PRIVATE_KEY not found in Script Properties");
    return;
  }

  const testData = "TEST|active|Premium|2025-12-31|Global|2025-01-15T10:00:00.000Z";
  const sigBytes = Utilities.computeRsaSha256Signature(testData, privateKey);
  const sigBase64 = Utilities.base64Encode(sigBytes);

  Logger.log("✅ Signature generation successful");
  Logger.log("Data: " + testData);
  Logger.log("Signature: " + sigBase64);
}
```

إذا ظهر `✅ Signature generation successful` — السيرفر جاهز.

### اختبار 2: إرسال طلب حقيقي من الـ Client

1. شغّل الـ Add-in
2. افحص سجلات الـ Logger: `License Synchronized: Premium (Status: Active)`
3. إذا ظهر `SECURITY ALERT: Response signature mismatch` — راجع:
   - هل Public Key في الـ Client يطابق Private Key في السيرفر؟
   - هل ساعة المستخدم منضبطة (timestamp skew ±5 دقائق)؟

---

## الجزء 5: ماذا لو اشتبهت في تسريب Private Key؟

1. **ولّد زوج مفاتيح جديد** (خطوات الجزء 1)
2. **حدّث Script Property** بالـ private key الجديد
3. **أصدر نسخة C# جديدة** بالـ public key الجديد
4. **ادفع تحديث إجباري** للمستخدمين (UpdateCheckResult.IsRequired = true)

الميزة: المفاتيح **منفصلة عن كود المصدر** — لا تحتاج إعادة بناء السيرفر.

---

## مقارنة الأمان: قبل / بعد

| الجانب | HMAC (قديم) | RSA (جديد) |
|---|---|---|
| Secret في الـ DLL | `API_SECRET` ← **كارثة إذا سُرب** | Public key فقط ← **آمن إذا سُرب** |
| تزوير استجابة ترخيص Premium | ممكن لأي مهاجم تقني | **مستحيل** بدون private key |
| Replay attack (استخدام استجابة قديمة) | ممكن | **محمي** بـ timestamp |
| تعديل ساعة الجهاز للغش | تأثيره محدود | مكتشف خلال ±5 دقائق |
| تبديل المفاتيح عند التسريب | يتطلب إعادة build كاملة | Script Property + نسخة client جديدة |

---

## خلاصة

بعد التنفيذ:
- ✅ `API_SECRET` يبقى كـ **طبقة أولى** (rate limiting + basic auth)
- ✅ RSA signature هي **الحاجز الأخير** — حتى لو اخترق المهاجم الطبقة الأولى
- ✅ **Zero-trust architecture** — الـ Client لا يثق بالسيرفر إلا بعد التحقق من التوقيع