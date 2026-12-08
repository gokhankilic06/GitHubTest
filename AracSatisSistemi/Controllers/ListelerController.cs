using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using AracSatisSistemi.Services;
using ClosedXML.Excel;

namespace AracSatisSistemi.Controllers
{
    public class ListelerController : Controller
    {
        private readonly AppDbContext _db;
        public ListelerController(AppDbContext db) => _db = db;

        // Araç Durum Listesi + Satış Sonuç Listesi
        // "Satış türü ve/veya tarih seçilerek liste alınabilmeli" gereksinimi.
        public async Task<IActionResult> Index(SatisTuru? satisTuru, DateTime? baslangic, DateTime? bitis, string? durumFiltre, string? dosyaNo)
        {
            ViewBag.SatisTuru = satisTuru;
            ViewBag.Baslangic = baslangic?.ToString("yyyy-MM-dd");
            ViewBag.Bitis = bitis?.ToString("yyyy-MM-dd");
            ViewBag.DurumFiltre = durumFiltre;
            ViewBag.DosyaNo = dosyaNo;
            ViewBag.TumDosyaNolar = await _db.Dosyalar.OrderByDescending(d => d.DosyaNo).Select(d => d.DosyaNo).ToListAsync();

            // Araç Durum Listesi: tüm dosyalar (durumuna / aktif-pasif ayrımına göre)
            var dosyaSorgu = _db.Dosyalar.AsQueryable();
            if (!string.IsNullOrWhiteSpace(dosyaNo)) dosyaSorgu = dosyaSorgu.Where(d => d.DosyaNo == dosyaNo);
            if (baslangic.HasValue) dosyaSorgu = dosyaSorgu.Where(d => d.KayitTarihi >= baslangic.Value);
            if (bitis.HasValue) dosyaSorgu = dosyaSorgu.Where(d => d.KayitTarihi <= bitis.Value);
            if (durumFiltre == "aktif")
            {
                dosyaSorgu = dosyaSorgu.Where(d => d.Durum == DosyaDurumu.Kayitli || d.Durum == DosyaDurumu.SatisaCikti);
            }
            else if (durumFiltre == "pasif")
            {
                dosyaSorgu = dosyaSorgu.Where(d => d.Durum == DosyaDurumu.Satildi || d.Durum == DosyaDurumu.IptalEdildi
                    || d.Durum == DosyaDurumu.IadeEdildi || d.Durum == DosyaDurumu.Kapandi
                    || d.Durum == DosyaDurumu.AliciyaTerkEdildi);
            }
            ViewBag.AracDurumListesi = await dosyaSorgu.OrderByDescending(d => d.KayitTarihi).ToListAsync();

            // Satış Sonuç Listesi: satış türü / tarih aralığına / dosya no'ya göre filtrelenmiş satışlar
            var satisSorgu = _db.Satislar.Include(s => s.Dosya).AsQueryable();
            if (!string.IsNullOrWhiteSpace(dosyaNo)) satisSorgu = satisSorgu.Where(s => s.Dosya!.DosyaNo == dosyaNo);
            if (satisTuru.HasValue) satisSorgu = satisSorgu.Where(s => s.SatisTuru == satisTuru.Value);
            if (baslangic.HasValue) satisSorgu = satisSorgu.Where(s => s.SatisTarihi >= baslangic.Value);
            if (bitis.HasValue) satisSorgu = satisSorgu.Where(s => s.SatisTarihi <= bitis.Value);
            ViewBag.SatisSonucListesi = await satisSorgu.OrderByDescending(s => s.SatisTarihi).ToListAsync();

            // "Satış Öncesi Liste" mini-formu için: Satış Takvimi'ndeki yaklaşan tarihler ve
            // her tarihte 1./2. Satış'ını bekleyen dosya sayıları (bkz. Komisyon İşlemleri'ndeki
            // aynı desen).
            var bugun = DateTime.Today;
            ViewBag.SatisGunleri = await _db.SatisTarihleri
                .Where(t => t.Tarih >= bugun)
                .OrderBy(t => t.Tarih)
                .Select(t => t.Tarih)
                .ToListAsync();
            var (birinciSayilari, ikinciSayilari) = await SatisTakvimiYardimcisi.PlanliDosyaSayilariGetir(_db);
            ViewBag.BirinciSatisSayilari = birinciSayilari;
            ViewBag.IkinciSatisSayilari = ikinciSayilari;

            return View();
        }

        // GET: /Listeler/SatisOncesiListe - İhaleden önce komisyona dağıtılacak, satış sonucu
        // elle doldurulacak boş sütunlu liste (bkz. kullanıcının paylaştığı örnek çıktı).
        public async Task<IActionResult> SatisOncesiListe(SatisTuru tur, DateTime tarih)
        {
            ViewBag.Tur = tur;
            ViewBag.Tarih = tarih;
            var dosyalar = await SatisOncesiListeYardimcisi.Getir(_db, tur, tarih);
            return View(dosyalar);
        }

        public async Task<IActionResult> SatisOncesiListeExcelIndir(SatisTuru tur, DateTime tarih)
        {
            var dosyalar = await SatisOncesiListeYardimcisi.Getir(_db, tur, tarih);
            var turGorunen = tur == SatisTuru.IkinciSatis ? "2. Satış" : "1. Satış";

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Satis_Oncesi_Liste");
            string[] baslik = { "Sıra No", "Dosya No", "Vergi Dairesi Adı", "Plaka", "Model Yılı Marka/Cinsi", "KDV (%)", "Muhammen Bedeli", "%75", "Teminat %5", "Satış Sonucu", "SB/MB" };
            for (int i = 0; i < baslik.Length; i++) ws.Cell(1, i + 1).Value = baslik[i];
            ws.Range(1, 1, 1, baslik.Length).Style.Font.Bold = true;

            int r = 2, sira = 1;
            foreach (var d in dosyalar)
            {
                ws.Cell(r, 1).Value = sira;
                ws.Cell(r, 2).Value = d.DosyaNo;
                ws.Cell(r, 3).Value = d.VergiDairesiAdi;
                ws.Cell(r, 4).Value = d.Plaka;
                ws.Cell(r, 5).Value = SatisOncesiListeYardimcisi.AracAdiGorunen(d);
                ws.Cell(r, 6).Value = d.KdvOrani;
                ws.Cell(r, 7).Value = d.MuhammenBedel;
                ws.Cell(r, 8).Value = Math.Round(d.MuhammenBedel * 0.75m, 2);
                ws.Cell(r, 9).Value = d.Teminat;
                r++; sira++;
            }
            if (r > 2)
            {
                ws.Range(1, 1, r - 1, baslik.Length).SetAutoFilter();
                ws.Cell(r, 1).Value = "TOPLAM";
                ws.Cell(r, 1).Style.Font.Bold = true;
                foreach (var sutun in new[] { 7, 8, 9 })
                {
                    var hucre = ws.Cell(r, sutun);
                    hucre.FormulaA1 = $"=SUM({ws.Cell(2, sutun).Address}:{ws.Cell(r - 1, sutun).Address})";
                    hucre.Style.Font.Bold = true;
                    hucre.Style.NumberFormat.Format = "#,##0.00";
                }
            }
            ws.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"SatisOncesiListe_{turGorunen.Replace(". ", "_").Replace(" ", "")}_{tarih:yyyyMMdd}.xlsx");
        }

        // Filtrelenmiş listeleri (Araç Durum Listesi + Satış Sonuç Listesi) Excel olarak indirir.
        public async Task<IActionResult> ExcelIndir(SatisTuru? satisTuru, DateTime? baslangic, DateTime? bitis, string? durumFiltre, string? dosyaNo)
        {
            var dosyaSorgu = _db.Dosyalar.AsQueryable();
            if (!string.IsNullOrWhiteSpace(dosyaNo)) dosyaSorgu = dosyaSorgu.Where(d => d.DosyaNo == dosyaNo);
            if (baslangic.HasValue) dosyaSorgu = dosyaSorgu.Where(d => d.KayitTarihi >= baslangic.Value);
            if (bitis.HasValue) dosyaSorgu = dosyaSorgu.Where(d => d.KayitTarihi <= bitis.Value);
            if (durumFiltre == "aktif")
            {
                dosyaSorgu = dosyaSorgu.Where(d => d.Durum == DosyaDurumu.Kayitli || d.Durum == DosyaDurumu.SatisaCikti);
            }
            else if (durumFiltre == "pasif")
            {
                dosyaSorgu = dosyaSorgu.Where(d => d.Durum == DosyaDurumu.Satildi || d.Durum == DosyaDurumu.IptalEdildi
                    || d.Durum == DosyaDurumu.IadeEdildi || d.Durum == DosyaDurumu.Kapandi
                    || d.Durum == DosyaDurumu.AliciyaTerkEdildi);
            }
            var aracListesi = await dosyaSorgu.OrderByDescending(d => d.KayitTarihi).ToListAsync();

            var satisSorgu = _db.Satislar.Include(s => s.Dosya).AsQueryable();
            if (!string.IsNullOrWhiteSpace(dosyaNo)) satisSorgu = satisSorgu.Where(s => s.Dosya!.DosyaNo == dosyaNo);
            if (satisTuru.HasValue) satisSorgu = satisSorgu.Where(s => s.SatisTuru == satisTuru.Value);
            if (baslangic.HasValue) satisSorgu = satisSorgu.Where(s => s.SatisTarihi >= baslangic.Value);
            if (bitis.HasValue) satisSorgu = satisSorgu.Where(s => s.SatisTarihi <= bitis.Value);
            var satisListesi = await satisSorgu.OrderByDescending(s => s.SatisTarihi).ToListAsync();

            using var wb = new XLWorkbook();

            var ws1 = wb.Worksheets.Add("Arac Durum Listesi");
            string[] b1 = { "Dosya No", "Plaka", "Marka", "Cins", "Adı Soyadı", "Genel Durum", "Durum", "Muhammen Bedel" };
            for (int i = 0; i < b1.Length; i++) ws1.Cell(1, i + 1).Value = b1[i];
            int r = 2;
            foreach (var d in aracListesi)
            {
                ws1.Cell(r, 1).Value = d.DosyaNo;
                ws1.Cell(r, 2).Value = d.Plaka;
                ws1.Cell(r, 3).Value = d.AracMarkasi;
                ws1.Cell(r, 4).Value = d.AracCinsi;
                ws1.Cell(r, 5).Value = d.AdiSoyadiUnvani;
                ws1.Cell(r, 6).Value = d.GenelDurumGorunen;
                ws1.Cell(r, 7).Value = d.DurumGorunenAd;
                ws1.Cell(r, 8).Value = d.MuhammenBedel;
                r++;
            }
            ws1.Columns().AdjustToContents();

            var ws2 = wb.Worksheets.Add("Satis Sonuc Listesi");
            string[] b2 = { "Dosya No", "Satış Türü", "Satış Tarihi", "Sonuç", "Satış Bedeli", "Alıcı" };
            for (int i = 0; i < b2.Length; i++) ws2.Cell(1, i + 1).Value = b2[i];
            r = 2;
            foreach (var s in satisListesi)
            {
                ws2.Cell(r, 1).Value = s.Dosya?.DosyaNo;
                ws2.Cell(r, 2).Value = s.SatisTuruGorunen;
                ws2.Cell(r, 3).Value = s.SatisTarihi;
                ws2.Cell(r, 4).Value = s.SonucGorunen;
                ws2.Cell(r, 5).Value = s.SatisBedeli;
                ws2.Cell(r, 6).Value = s.AliciAdiSoyadi;
                r++;
            }
            ws2.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Listeler_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
        }
    }
}
