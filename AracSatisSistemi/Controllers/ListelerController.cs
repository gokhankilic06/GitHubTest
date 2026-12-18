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

            return View();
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
            ExcelStilYardimcisi.BaslikSatiriniStille(ws1, 1, b1.Length);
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
            ExcelStilYardimcisi.VeriAlaniniStille(ws1, 2, r - 1, b1.Length);
            ExcelStilYardimcisi.ParaSutunuBicimle(ws1, 8, 2, r - 1);
            if (r > 2) ws1.Range(1, 1, r - 1, b1.Length).SetAutoFilter();
            ExcelStilYardimcisi.SayfayiHazirla(ws1, yatay: false);

            var ws2 = wb.Worksheets.Add("Satis Sonuc Listesi");
            string[] b2 = { "Dosya No", "Satış Türü", "Satış Tarihi", "Sonuç", "Satış Bedeli", "Alıcı" };
            for (int i = 0; i < b2.Length; i++) ws2.Cell(1, i + 1).Value = b2[i];
            ExcelStilYardimcisi.BaslikSatiriniStille(ws2, 1, b2.Length);
            r = 2;
            foreach (var s in satisListesi)
            {
                ws2.Cell(r, 1).Value = s.Dosya?.DosyaNo;
                ws2.Cell(r, 2).Value = s.SatisTuruGorunen;
                ws2.Cell(r, 3).Value = s.SatisTarihi.ToString("dd.MM.yyyy");
                ws2.Cell(r, 4).Value = s.SonucGorunen;
                ws2.Cell(r, 5).Value = s.SatisBedeli;
                ws2.Cell(r, 6).Value = s.AliciAdiSoyadi;
                r++;
            }
            ExcelStilYardimcisi.VeriAlaniniStille(ws2, 2, r - 1, b2.Length);
            ExcelStilYardimcisi.ParaSutunuBicimle(ws2, 5, 2, r - 1);
            if (r > 2) ws2.Range(1, 1, r - 1, b2.Length).SetAutoFilter();
            ExcelStilYardimcisi.SayfayiHazirla(ws2, yatay: false);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Listeler_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
        }
    }
}
