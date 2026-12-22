using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using AracSatisSistemi.Services;

namespace AracSatisSistemi.Controllers
{
    // YAZIŞMA ekranı: dosya no girilince borçlu/alıcı/araç bilgileri ve satışla ilgili
    // mali özet (KDV, Damga Vergisi, Toplam, Otopark, Kalan Tutar) otomatik gelir.
    // Ayrıca bu bilgilerle "[Vergi Dairesi]" ve "Üst Yazı" butonlarından Word belgesi üretilir.
    public class YazismaController : Controller
    {
        private readonly AppDbContext _db;
        public YazismaController(AppDbContext db) => _db = db;

        public async Task<IActionResult> Index(string? dosyaNo)
        {
            var tumDosyaNolar = await _db.Dosyalar.OrderBy(d => d.DosyaNo).Select(d => d.DosyaNo).ToListAsync();
            ViewBag.TumDosyaNolar = tumDosyaNolar;

            if (string.IsNullOrWhiteSpace(dosyaNo))
            {
                dosyaNo = tumDosyaNolar.LastOrDefault();
            }
            ViewBag.DosyaNo = dosyaNo;

            if (dosyaNo == null)
            {
                return View();
            }

            var veri = await SatisMaliOzetHesaplayici.Getir(_db, dosyaNo);
            if (veri == null)
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya bulunamadı.";
                return View();
            }

            ViewBag.Dosya = veri.Dosya;
            ViewBag.Satis = veri.Satis;
            ViewBag.SatisBedeli = veri.SatisBedeli;
            ViewBag.KdvTutari = veri.KdvTutari;
            ViewBag.DvTutari = veri.DvTutari;
            ViewBag.ToplamTutar = veri.ToplamTutar;
            ViewBag.OtoparkTutari = veri.OtoparkTutari;
            ViewBag.CekiciBedeli = veri.CekiciBedeli;
            ViewBag.KalanTutar = veri.KalanTutar;

            var mevcutIndex = tumDosyaNolar.IndexOf(dosyaNo);
            ViewBag.OncekiDosyaNo = mevcutIndex > 0 ? tumDosyaNolar[mevcutIndex - 1] : null;
            ViewBag.SonrakiDosyaNo = mevcutIndex >= 0 && mevcutIndex < tumDosyaNolar.Count - 1 ? tumDosyaNolar[mevcutIndex + 1] : null;

            // KEYS Şablon 2/3 butonlarının gösterilip gösterilmeyeceği - bkz.
            // Madde6183TarihTalepIndir, AliciyaTerkFarkBildirimIndir.
            var ilgiliSatis = veri.Dosya.Madde6183_86TalepIcinIlgiliSatis;
            var terkVarMi = veri.Dosya.IptalIade?.AliciyaTerkSecildi ?? false;
            var ihaleFarki = veri.Dosya.IkiIhaleArasiFark;
            ViewBag.Madde6183TalepUygunMu = ilgiliSatis != null;
            ViewBag.AliciyaTerkVeyaFarkVarMi = terkVarMi || ihaleFarki != null;

            // "Tek Satış Yazısı" ve "Alıcıya Terk + Tek Satış Yazısı" butonları - idarenin
            // gerçek yazı örnekleriyle birebir aynı dille, 1./2. Satış ve (varsa) Tek Satış'ın
            // GERÇEK sonuçlarını anlatıp tek satış talep eder / tahsil+terk talep eder.
            var birinciSatis = veri.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.BirinciSatis);
            var ikinciSatis = veri.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.IkinciSatis);
            var tekSatis = veri.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.Madde6183_86);

            // Aynı koşul: Dosya.Asama == Madde6183_86Bekliyor iken 1. ve 2. Satış her zaman mevcuttur.
            ViewBag.TekSatisTalepUygunMu = ilgiliSatis != null && birinciSatis != null && ikinciSatis != null;
            if ((bool)ViewBag.TekSatisTalepUygunMu)
            {
                ViewBag.TekSatisTalepIcerik = YazismaBelgeOlusturucu.TekSatisTalepIcerik(veri.Dosya, birinciSatis!, ikinciSatis!);
            }

            var terkEdilenSatis = veri.Dosya.TerkEdilecekSatis;
            ViewBag.AliciyaTerkTekSatisUygunMu = terkEdilenSatis != null && tekSatis != null && birinciSatis != null && ikinciSatis != null;
            if ((bool)ViewBag.AliciyaTerkTekSatisUygunMu)
            {
                ViewBag.AliciyaTerkTekSatisIcerik = YazismaBelgeOlusturucu.AliciyaTerkTekSatisIcerik(veri.Dosya, birinciSatis!, ikinciSatis!, tekSatis!, terkEdilenSatis!);
            }

            // Her Word belgesinin "PDF Olarak Kaydet" ile ürettiği PDF'in TAM OLARAK aynı
            // belgenin metnini içermesi için (bkz. YazismaBelgeOlusturucu), ekranda gizli
            // birer önizleme alanı olarak bu içerikler burada hazırlanır.
            ViewBag.IcYazismaIcerik = YazismaBelgeOlusturucu.IcYazismaIcerik(
                veri.Dosya, veri.Satis, veri.KdvTutari, veri.DvTutari, veri.ToplamTutar, veri.OtoparkTutari, veri.TahsilTarihi);

            if (ilgiliSatis != null)
            {
                var bugun = DateTime.Today;
                var yillikIhaleTarihleri = await _db.SatisTarihleri
                    .Where(t => t.Tarih >= bugun)
                    .OrderBy(t => t.Tarih)
                    .Select(t => t.Tarih)
                    .Take(5)
                    .ToListAsync();
                ViewBag.Madde6183TalepIcerik = YazismaBelgeOlusturucu.Madde6183TekSatisTarihTalepIcerik(veri.Dosya, ilgiliSatis, yillikIhaleTarihleri);
            }

            if (terkVarMi || ihaleFarki != null)
            {
                ViewBag.AliciyaTerkFarkIcerik = YazismaBelgeOlusturucu.AliciyaTerkVeFarkBildirimIcerik(veri.Dosya, veri.Dosya.IptalIade, ihaleFarki);
            }

            return View();
        }

        public async Task<IActionResult> VergiDairesiYazisiIndir(string dosyaNo)
        {
            var veri = await SatisMaliOzetHesaplayici.Getir(_db, dosyaNo);
            if (veri == null)
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            var belge = YazismaBelgeOlusturucu.VergiDairesiYazisiOlustur(veri.Dosya, veri.Satis, veri.KdvTutari, veri.DvTutari, veri.ToplamTutar, veri.OtoparkTutari, veri.TahsilTarihi);
            var dosyaAdi = $"{veri.Dosya.DosyaNo.Replace("/", "_")}_{veri.Dosya.VergiDairesiAdi}_Yazi.docx";
            return File(belge, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", dosyaAdi);
        }

        public async Task<IActionResult> UstYaziIndir(string dosyaNo)
        {
            var veri = await SatisMaliOzetHesaplayici.Getir(_db, dosyaNo);
            if (veri == null)
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            var belge = YazismaBelgeOlusturucu.UstYaziOlustur(veri.Dosya, veri.Satis, veri.KdvTutari, veri.DvTutari, veri.ToplamTutar, veri.OtoparkTutari, veri.TahsilTarihi);
            var dosyaAdi = $"{veri.Dosya.DosyaNo.Replace("/", "_")}_UstYazi.docx";
            return File(belge, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", dosyaAdi);
        }

        // KEYS Şablon 2: 6183/86 Tek Satış Tarih Talep Yazısı - yalnızca dosya şu an
        // "6183/86 Bekliyor" aşamasındaysa (bkz. Dosya.Madde6183_86TalepIcinIlgiliSatis) uygundur.
        public async Task<IActionResult> Madde6183TarihTalepIndir(string dosyaNo)
        {
            var veri = await SatisMaliOzetHesaplayici.Getir(_db, dosyaNo);
            var ilgiliSatis = veri?.Dosya.Madde6183_86TalepIcinIlgiliSatis;
            if (veri == null || ilgiliSatis == null)
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya şu an 6183/86 Tek Satış tarihi talep etmeye uygun durumda değil.";
                return RedirectToAction(nameof(Index), new { dosyaNo });
            }

            var bugun = DateTime.Today;
            var yillikIhaleTarihleri = await _db.SatisTarihleri
                .Where(t => t.Tarih >= bugun)
                .OrderBy(t => t.Tarih)
                .Select(t => t.Tarih)
                .Take(5)
                .ToListAsync();

            var belge = YazismaBelgeOlusturucu.Madde6183TekSatisTarihTalepYazisiOlustur(veri.Dosya, ilgiliSatis, yillikIhaleTarihleri);
            var dosyaAdi = $"{veri.Dosya.DosyaNo.Replace("/", "_")}_6183-86_TarihTalebi.docx";
            return File(belge, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", dosyaAdi);
        }

        // KEYS Şablon 3: Alıcıya Terk ve İhale Farkı Bildirim Yazısı - dosya "Alıcıya Terk"
        // edilmişse ve/veya İki İhale Arası Fark oluşmuşsa uygundur.
        public async Task<IActionResult> AliciyaTerkFarkBildirimIndir(string dosyaNo)
        {
            var veri = await SatisMaliOzetHesaplayici.Getir(_db, dosyaNo);
            var terkVarMi = veri?.Dosya.IptalIade?.AliciyaTerkSecildi ?? false;
            var fark = veri?.Dosya.IkiIhaleArasiFark;
            if (veri == null || (!terkVarMi && fark == null))
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya için Alıcıya Terk işlemi veya İki İhale Arası Fark bulunamadı.";
                return RedirectToAction(nameof(Index), new { dosyaNo });
            }

            var belge = YazismaBelgeOlusturucu.AliciyaTerkVeFarkBildirimYazisiOlustur(veri.Dosya, veri.Dosya.IptalIade, fark);
            var dosyaAdi = $"{veri.Dosya.DosyaNo.Replace("/", "_")}_AliciyaTerkFarkBildirimi.docx";
            return File(belge, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", dosyaAdi);
        }

        // Tek Satış Yazısı: yalnızca dosya şu an "6183/86 Bekliyor" aşamasındaysa (1. ve 2.
        // Satış'ın ikisi de sonuçlanmış) uygundur.
        public async Task<IActionResult> TekSatisTalepIndir(string dosyaNo)
        {
            var veri = await SatisMaliOzetHesaplayici.Getir(_db, dosyaNo);
            var birinciSatis = veri?.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.BirinciSatis);
            var ikinciSatis = veri?.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.IkinciSatis);
            if (veri == null || veri.Dosya.Madde6183_86TalepIcinIlgiliSatis == null || birinciSatis == null || ikinciSatis == null)
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya şu an Tek Satış talep etmeye uygun durumda değil.";
                return RedirectToAction(nameof(Index), new { dosyaNo });
            }

            var belge = YazismaBelgeOlusturucu.TekSatisTalepYazisiOlustur(veri.Dosya, birinciSatis, ikinciSatis);
            var dosyaAdi = $"{veri.Dosya.DosyaNo.Replace("/", "_")}_TekSatisTalebi.docx";
            return File(belge, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", dosyaAdi);
        }

        // Alıcıya Terk + Tek Satış Yazısı: yalnızca dosya "Alıcıya Terk Bekliyor" aşamasında
        // VE süreç 6183/86 Tek Satış üzerinden gelmişse (bkz. Dosya.TerkEdilecekSatis) uygundur.
        public async Task<IActionResult> AliciyaTerkTekSatisIndir(string dosyaNo)
        {
            var veri = await SatisMaliOzetHesaplayici.Getir(_db, dosyaNo);
            var birinciSatis = veri?.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.BirinciSatis);
            var ikinciSatis = veri?.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.IkinciSatis);
            var tekSatis = veri?.Dosya.Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.Madde6183_86);
            var terkEdilenSatis = veri?.Dosya.TerkEdilecekSatis;
            if (veri == null || terkEdilenSatis == null || tekSatis == null || birinciSatis == null || ikinciSatis == null)
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya şu an Alıcıya Terk + Tek Satış yazısı için uygun durumda değil.";
                return RedirectToAction(nameof(Index), new { dosyaNo });
            }

            var belge = YazismaBelgeOlusturucu.AliciyaTerkTekSatisYazisiOlustur(veri.Dosya, birinciSatis, ikinciSatis, tekSatis, terkEdilenSatis);
            var dosyaAdi = $"{veri.Dosya.DosyaNo.Replace("/", "_")}_AliciyaTerkTekSatis.docx";
            return File(belge, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", dosyaAdi);
        }

    }
}
