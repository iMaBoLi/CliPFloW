# ClipFlow

مدیر هوشمند، سبک و کاملاً آفلاین کلیپ‌بورد برای ویندوز ۱۰ و ۱۱ (C# / WPF / SQLite).

## اجرا
نیازمند [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0):

```
dotnet run --project src/ClipFlow
```

ساخت فایل اجرایی تکی:

```
dotnet publish src/ClipFlow -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```
