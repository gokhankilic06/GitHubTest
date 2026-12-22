using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using AracSatisSistemi.Models;

namespace AracSatisSistemi.Data
{
    // Her POST isteğini (sayfa görüntüleme değil, kayıt ekleme/düzenleme/silme gibi
    // durum değiştiren işlemleri) VE her belge/Excel indirme işlemini (sonucu bir
    // FileResult olan GET istekleri - ör. ExcelYedekIndir, SatisKarariExcelIndir)
    // IslemKayitlari tablosuna yazan genel (global) action filter - Kullanıcılar
    // (istatistik) sayfasındaki "hangi işlemleri yaptı" listesi ve genel denetim izi
    // (audit log) için. Program.cs'te tüm controller'lara otomatik uygulanır (bkz.
    // AddControllersWithViews). Giriş/Kayıt Ol/Çıkış ayrıca GirisKaydi ile takip
    // edildiğinden burada tekrar loglanmaz. İndirme işlemleri tek tek işaretlenmek
    // yerine sonuç tipinden (FileResult) otomatik tespit edilir - yeni bir indirme
    // action'ı eklendiğinde ayrıca burada bir şey güncellemeye gerek kalmaz.
    public class IslemKaydiFiltresi : IAsyncActionFilter
    {
        private readonly AppDbContext _db;
        private readonly DegisiklikTamponu _degisiklikTamponu;
        public IslemKaydiFiltresi(AppDbContext db, DegisiklikTamponu degisiklikTamponu)
        {
            _db = db;
            _degisiklikTamponu = degisiklikTamponu;
        }

        private static readonly HashSet<string> HaricTutulanlar = new(StringComparer.OrdinalIgnoreCase)
        {
            "Hesap/Giris", "Hesap/KayitOl", "Hesap/Cikis"
        };

        // Controller/Action adlarından daha okunur, Türkçe bir işlem açıklaması üretir;
        // eşleşme yoksa ham "Controller/Action" değerine düşer.
        private static readonly Dictionary<string, string> Aciklamalar = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Dosya/Create"] = "Yeni dosya kaydı oluşturdu",
            ["Dosya/Edit"] = "Dosya bilgilerini düzenledi",
            ["Dosya/Sil"] = "Dosya kaydını sildi",
            ["Satis/SonucGir"] = "Satış sonucu girdi",
            ["Satis/Edit"] = "Satış bilgilerini düzenledi",
            ["AliciOdeme/Gir"] = "Alıcı ödeme bilgilerini kaydetti",
            ["IptalIade/Islem"] = "Satış iptal/iade işlemi yaptı",
            ["IptalIade/Kapat"] = "Dosya kapattı",
            ["IptalIade/AliciyaTerk"] = "Alıcıya terk işlemi kaydetti",
            ["IptalIade/AliciSuresindeGitmedi"] = "\"Alıcı süresinde gitmedi\" işaretledi",
            ["Komisyon/Create"] = "Komisyon oturumu ekledi",
            ["Komisyon/Sil"] = "Komisyon oturumu sildi",
            ["Otopark/Ekle"] = "Otopark ekledi",
            ["Otopark/Duzenle"] = "Otopark bilgilerini düzenledi",
            ["Otopark/Sil"] = "Otopark sildi",
            ["SatisTakvimi/Ekle"] = "Satış takvimine tarih ekledi",
            ["SatisTakvimi/TopluEkle"] = "Satış takvimine toplu tarih ekledi",
            ["SatisTakvimi/ExcelYukle"] = "Satış takvimine Excel'den tarih yükledi",
            ["SatisTakvimi/Sil"] = "Satış takviminden tarih sildi",
            ["Hesap/SifreDegistir"] = "Kendi şifresini değiştirdi",
            ["Ayarlar/KullaniciEkle"] = "Yeni kullanıcı ekledi",
            ["Ayarlar/KullaniciSil"] = "Kullanıcı sildi",
            ["Ayarlar/KullaniciSifreSifirla"] = "Bir kullanıcının şifresini sıfırladı",
            ["Ayarlar/DavetKoduGuncelle"] = "Davet kodunu güncelledi",
            ["Ayarlar/ExcelYedekIndir"] = "Excel veri yedeğini indirdi",
            ["Ayarlar/VeritabaniYedekIndir"] = "SQLite veritabanı dosyasını indirdi",
            ["Ayarlar/AccessYedekOlustur"] = "Access (.accdb) yedek dosyasını indirdi",
            ["Dosya/ExcelIndir"] = "Dosya detayını Excel'e aktardı",
            ["Dosya/IhaleTutanagiExcelIndir"] = "İhale Tutanağı'nı Excel'e aktardı",
            ["Istatistik/ExcelIndir"] = "İstatistik raporunu Excel'e aktardı",
            ["Listeler/ExcelIndir"] = "Listeler ekranını Excel'e aktardı",
            ["Satis/ListeExcelIndir"] = "Satış listesini Excel'e aktardı",
            ["SatisTakvimi/ExcelIndir"] = "Satış takvimini Excel'e aktardı",
            ["TutanakRapor/ExcelIndir"] = "Tutanak ve Raporlar listesini Excel'e aktardı",
            ["TutanakRapor/SatisKarariExcelIndir"] = "Satış Kararı'nı Excel'e aktardı",
            ["TutanakRapor/SorguExcelIndir"] = "Sorgu sonucunu Excel'e aktardı",
            ["Yazisma/VergiDairesiYazisiIndir"] = "Vergi Dairesi yazısını indirdi",
            ["Yazisma/UstYaziIndir"] = "Üst yazı belgesini indirdi",
            ["Yazisma/TekSatisTalepIndir"] = "Tek Satış Yazısı'nı indirdi",
            ["Yazisma/AliciyaTerkTekSatisIndir"] = "Alıcıya Terk + Tek Satış Yazısı'nı indirdi",
            ["Yedekleme/Indir"] = "Bir yedek dosyasını indirdi",
        };

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var executedContext = await next();

            if (context.HttpContext.User.Identity?.IsAuthenticated != true) return;

            var indirmeMi = executedContext.Result is FileResult;
            var postMu = string.Equals(context.HttpContext.Request.Method, "POST", StringComparison.OrdinalIgnoreCase);
            // Sayfa görüntüleme (sade GET) loglanmaz; yalnızca durum değiştiren (POST)
            // işlemler ve belge/Excel indirme (sonucu FileResult olan) istekler loglanır.
            if (!postMu && !indirmeMi) return;

            var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
            var action = context.RouteData.Values["action"]?.ToString() ?? "";
            var anahtar = $"{controller}/{action}";
            if (HaricTutulanlar.Contains(anahtar)) return;

            var detayParcalari = context.ActionArguments
                .Where(kv => kv.Value != null && (kv.Value is int or string || kv.Value.GetType().IsPrimitive))
                .Select(kv => $"{kv.Key}={kv.Value}")
                .Take(5);

            var aciklama = Aciklamalar.TryGetValue(anahtar, out var bilinenAciklama)
                ? bilinenAciklama
                : (indirmeMi && !postMu ? $"{anahtar} ile bir dosya indirdi" : string.Join(", ", detayParcalari));

            // SaveChanges sırasında AppDbContext.DegisiklikleriTopla tarafından tespit edilen
            // "alan: eski değer -> yeni değer" satırları (varsa) açıklamaya eklenir.
            if (_degisiklikTamponu.Degisiklikler.Count > 0)
            {
                var diffMetni = $"[{string.Join("; ", _degisiklikTamponu.Degisiklikler.Take(15))}]";
                aciklama = string.IsNullOrWhiteSpace(aciklama) ? diffMetni : $"{aciklama} {diffMetni}";
                _degisiklikTamponu.Degisiklikler.Clear();
            }

            _db.IslemKayitlari.Add(new IslemKaydi
            {
                KullaniciAdi = context.HttpContext.User.Identity!.Name ?? "?",
                Zaman = DateTime.Now,
                Controller = controller,
                Action = action,
                Detay = aciklama,
                IpAdresi = context.HttpContext.Connection.RemoteIpAddress?.ToString()
            });
            await _db.SaveChangesAsync();
        }
    }
}
