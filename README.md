# ClipFlow

مدیر هوشمند، سبک و کاملاً آفلاین کلیپ‌بورد برای ویندوز ۱۰ و ۱۱ (C# / WPF / SQLite).

## امکانات
- ثبت خودکار متن، لینک، کد، ایمیل، تلفن، تصویر و فایل؛ رمزها و کدهای یک‌بارمصرف ذخیره نمی‌شوند.
- جست‌وجوی لحظه‌ای، فیلتر نوع و تاریخ، سنجاق، علاقه‌مندی، مجموعه و دسته‌ی سفارشی.
- ابزارهای متن، Smart Paste، قالب‌های آماده، Multi Paste و پیست سریع.
- پنل شناور، System Tray، تم روشن و تاریک با چهار رنگ.
- آمار استفاده، رمزگذاری AES-256، خروجی و بازیابی (با رمز اختیاری) و پاک‌سازی کامل.

## میانبرهای پیش‌فرض
| کار | میانبر |
|---|---|
| پنل شناور | `Ctrl+Shift+V` |
| تاریخچه | `Ctrl+Shift+H` |
| توقف / ادامه‌ی ثبت | `Ctrl+Shift+X` |
| مورد بعدی صف | `Ctrl+Shift+N` |
| پیست سریع ۱ تا ۹ | `Ctrl+Alt+1…9` |

همه از تنظیمات قابل تغییرند.

## اجرا
نیازمند [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0):

```
dotnet run --project src/ClipFlow
```

ساخت فایل اجرایی تکی:

```
dotnet publish src/ClipFlow -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```
