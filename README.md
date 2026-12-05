# ETABS Tools — Load Combinations (ECP)
Created by Ahmed Elsayed

## التسطيب (زرار واحد)
1. اقفل ETABS.
2. فك الـ zip ودبل كليك على **Install.bat**.
   - بيدوّر على ETABS 22 أو 23 (نسخ 2024–2025) عندك
   - لو .NET 8 SDK مش موجود بينزّله لوحده (مرة واحدة، من غير صلاحيات Admin)
   - بيبني الـ plugin على الـ ETABSv1.dll بتاع نسختك
   - بيحطه في: `%LOCALAPPDATA%\EtabsTools\ETABS <رقم النسخة>\EtabsTools.dll`
3. بيضيف الأداة لقايمة ETABS لوحده (`Tools > Load Combinations`) — بياخد نسخة احتياطية من ETABS.ini الأول.
   - لو ETABS عمره ما اتفتح على الجهاز: افتحه مرة واقفله وشغّل Install.bat تاني.
   - لو ماقدرش يضيفها لوحده، هيقولك ويحط المسار في الـ clipboard.

## الاستخدام
- اختار الـ load cases وα والحالات.
- علّم على الـ combos اللي عايزها من الجدول، أو استخدم: Select all / Select none / Ultimate only / Working only.
- Create in ETABS ← بيعمل المتعلّم عليه بس.

## التفعيل (مين يقدر يستخدمها)
- أول ما الأداة تفتح على جهاز جديد بتطلع شاشة **Activation** فيها **Machine ID**.
- الزميل يبعتلك الـ ID، وانت تضيفه سطر في `licenses.txt` على GitHub:
  `A1B2-C3D4-E5F6-0718 | Mohamed | 2027-12-31`  (التاريخ اختياري)
- توقف حد: امسح السطر بتاعه. بيتقفل أول مرة يفتح الأداة وهو على النت.
- من غير نت: آخر تفعيل ناجح بيفضل شغال 14 يوم.
- الملف public: اكتب أسامي أولى أو حروف بس.

## التحديث
زرار **Check for updates** جوه الأداة:
بيشوف لو فيه نسخة جديدة على GitHub، ينزّلها، ولما تقفل ETABS بتتسطب لوحدها في نفس المكان،
فمش محتاج تعمل Add Plug-In تاني.

## ملاحظات
- الأسماء: `ULT01..ULT22` و `WRK01..WRK20` بنفس أرقام الشيت، والـ special: `ULT-S..` و `WRK-S..`، والـ envelopes: `ENV-ULT` و `ENV-WRK`.
- "Skip −RESP duplicates": نتايج الـ response spectrum في ETABS موجبة دايمًا، فالـ combos اللي فيها ‎-RESP‎ بتطلع نفس نتيجة الموجبة بالظبط.
- لو حاجة وقفت في التسطيب، ابعت السطور الحمرا.
