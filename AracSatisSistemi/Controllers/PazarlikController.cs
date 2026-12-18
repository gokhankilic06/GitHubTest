using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using AracSatisSistemi.Services;

namespace AracSatisSistemi.Controllers
{
    // PAZARLIK VE 6183/86 TEK SATIŞ ekranı: bu iki satış türünün, 1./2. Satış'ın aksine
    // Satış Takvimi'nde sabit bir tarihi olmadığından, herhangi bir tarih/saat girilerek
    // komisyon oturumu açılabildiği kendi sayfası. Kayıt, Komisyon/Create action'ı
    // üzerinden aynı KomisyonOturumu tablosuna yazılır (bkz. KomisyonController).
    public class PazarlikController : Controller
    {
        private readonly AppDbContext _db;
        public PazarlikController(AppDbContext db) => _db = db;

        public async Task<IActionResult> Index()
        {
            ViewBag.VarsayilanKomisyon = await _db.KomisyonAyarlari.FirstOrDefaultAsync();
            ViewBag.PazarlikBekleyenDosyalar = await PazarlikDosyaYardimcisi.BekleyenDosyalariGetir(_db, SatisTuru.Pazarlik);
            ViewBag.Madde6183BekleyenDosyalar = await PazarlikDosyaYardimcisi.BekleyenDosyalariGetir(_db, SatisTuru.Madde6183_86);

            // Önce komisyon kurulup ardından Pazarlık/6183-86 sonucu girileceğinden (bkz. iş
            // akışı), bu ekrandan hiç ayrılmadan daha önce açılmış Pazarlık/6183-86 komisyon
            // oturumlarını ve "Sonuç Gir" bağlantılarını da burada gösteriyoruz - ayrı Komisyon
            // İşlemleri sayfasına gitmeye gerek kalmasın diye (bkz. KomisyonController.Index
            // aynı mantık).
            var oturumlar = (await _db.KomisyonOturumlari
                .Where(k => k.SatisTuru == SatisTuru.Pazarlik || k.SatisTuru == SatisTuru.Madde6183_86)
                .ToListAsync())
                .OrderByDescending(k => k.SatisTarihi)
                .ThenByDescending(k => k.SatisSaati)
                .ToList();
            var oturumIdleri = oturumlar.Select(o => o.Id).ToList();
            var baglantilar = await _db.KomisyonOturumuDosyalari.Where(b => oturumIdleri.Contains(b.KomisyonOturumuId)).ToListAsync();
            var dosyaIdleri = baglantilar.Select(b => b.DosyaId).Distinct().ToList();
            var dosyalar = await _db.Dosyalar.Where(d => dosyaIdleri.Contains(d.Id)).ToListAsync();
            ViewBag.OturumDosyalari = baglantilar
                .GroupBy(b => b.KomisyonOturumuId)
                .ToDictionary(g => g.Key, g => g.Select(b => dosyalar.FirstOrDefault(d => d.Id == b.DosyaId)).Where(d => d != null).Cast<Dosya>().ToList());

            return View(oturumlar);
        }

        // GET: /Pazarlik/Liste - 1. ve 2. Satış'ta satılamayıp o ana kadar Pazarlık havuzunda
        // birikmiş TÜM dosyaların, pazarlık oturumunda kullanılacak (Teklif Edilen Bedel/Alıcı
        // sütunları elle doldurulacak) yazdırılabilir/Excel'e aktarılabilir listesi.
        public async Task<IActionResult> Liste()
        {
            var dosyalar = await PazarlikDosyaYardimcisi.BekleyenDosyalariGetir(_db, SatisTuru.Pazarlik);
            return View(dosyalar);
        }

        public async Task<IActionResult> ListeExcelIndir()
        {
            var dosyalar = await PazarlikDosyaYardimcisi.BekleyenDosyalariGetir(_db, SatisTuru.Pazarlik);
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Pazarlik_Listesi");
            string[] baslik = { "Sıra No", "Dosya No", "Vergi Dairesi", "Plaka", "Model", "Markası/Cinsi", "Muhammen Bedel", "İlk Pazarlık Denemesi", "Vergi Dairesine İade Son Tarihi", "Teklif Edilen Bedel", "Alıcı Adı Soyadı" };
            for (int i = 0; i < baslik.Length; i++) ws.Cell(1, i + 1).Value = baslik[i];
            ExcelStilYardimcisi.BaslikSatiriniStille(ws, 1, baslik.Length);

            int r = 2, sira = 1;
            foreach (var d in dosyalar)
            {
                var ilkPazarlik = d.Satislar.Where(s => s.SatisTuru == SatisTuru.Pazarlik).OrderBy(s => s.Id).FirstOrDefault();
                ws.Cell(r, 1).Value = sira;
                ws.Cell(r, 2).Value = d.DosyaNo;
                ws.Cell(r, 3).Value = d.VergiDairesiAdi;
                ws.Cell(r, 4).Value = d.Plaka;
                ws.Cell(r, 5).Value = d.ModelYili;
                ws.Cell(r, 6).Value = string.IsNullOrWhiteSpace(d.AracTipi) ? $"{d.AracMarkasi} ({d.AracCinsi})" : $"{d.AracMarkasi} / {d.AracTipi} ({d.AracCinsi})";
                ws.Cell(r, 7).Value = d.MuhammenBedel;
                ws.Cell(r, 8).Value = ilkPazarlik?.SatisTarihi.ToString("dd.MM.yyyy") ?? "-";
                ws.Cell(r, 9).Value = d.PazarlikIadeSonTarihi?.ToString("dd.MM.yyyy") ?? "-";
                r++; sira++;
            }
            var sonVeriSatiri = r - 1;
            ExcelStilYardimcisi.VeriAlaniniStille(ws, 2, sonVeriSatiri, baslik.Length);
            ExcelStilYardimcisi.ParaSutunuBicimle(ws, 7, 2, sonVeriSatiri);
            if (sonVeriSatiri >= 2)
            {
                ws.Range(1, 1, sonVeriSatiri, baslik.Length).SetAutoFilter();
                ws.Cell(r, 1).Value = "TOPLAM";
                var toplamHucre = ws.Cell(r, 7);
                toplamHucre.FormulaA1 = $"=SUM({ws.Cell(2, 7).Address}:{ws.Cell(sonVeriSatiri, 7).Address})";
                toplamHucre.Style.NumberFormat.Format = "#,##0.00";
                ExcelStilYardimcisi.ToplamSatiriniStille(ws, r, baslik.Length);
            }
            ExcelStilYardimcisi.SayfayiHazirla(ws);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            var dosyaAdi = $"PazarlikListesi_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", dosyaAdi);
        }
    }
}
