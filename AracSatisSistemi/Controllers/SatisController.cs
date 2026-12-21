using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using AracSatisSistemi.Services;
using ClosedXML.Excel;

namespace AracSatisSistemi.Controllers
{
    public class SatisController : Controller
    {
        private readonly AppDbContext _db;
        public SatisController(AppDbContext db) => _db = db;

        // Her satış türünün sonuç girişine uygun olması için dosyanın Asama'sının (bkz.
        // Dosya.Asama - tüm dallanma mantığının tek kaynağı) hangi değerde olması gerektiği.
        private static readonly Dictionary<SatisTuru, Dosya.SurecAsamasi> BeklenenAsama = new()
        {
            [SatisTuru.BirinciSatis] = Dosya.SurecAsamasi.BirinciSatisBekliyor,
            [SatisTuru.IkinciSatis] = Dosya.SurecAsamasi.IkinciSatisBekliyor,
            [SatisTuru.Pazarlik] = Dosya.SurecAsamasi.PazarlikBekliyor,
            [SatisTuru.Madde6183_86] = Dosya.SurecAsamasi.Madde6183_86Bekliyor
        };

        // Belleğe alınmış (Satislar dahil) bir dosyanın, verilen tür için şu an sonuç
        // girilmeye uygun olup olmadığını kontrol eder.
        private static bool TurGecerliMi(Dosya dosya, SatisTuru tur)
        {
            // Pazarlık, 1./2. Satış'ın aksine tek seferlik değildir: alıcı çıkmadığı sürece 6 ay
            // 15 günlük süre dolana kadar sınırsız sayıda yeniden denenebilir (bkz. Dosya.Asama,
            // PazarlikIadeSonTarihi) - bu yüzden daha önce bir Pazarlık kaydı girilmiş olması tek
            // başına engel değildir; belirleyici olan hâlâ Asama == PazarlikBekliyor olmasıdır.
            if (tur != SatisTuru.Pazarlik && dosya.Satislar.Any(s => s.SatisTuru == tur)) return false;
            return BeklenenAsama.TryGetValue(tur, out var beklenen) && dosya.Asama == beklenen;
        }

        // Bir dosya için şu an sonuç girilmeye uygun olan (varsa) türü ve önerilen tarihi bulur.
        private static (SatisTuru tur, DateTime tarih)? SonrakiAdim(Dosya dosya)
        {
            foreach (var tur in new[] { SatisTuru.BirinciSatis, SatisTuru.IkinciSatis, SatisTuru.Pazarlik, SatisTuru.Madde6183_86 })
            {
                if (!TurGecerliMi(dosya, tur)) continue;
                var tarih = tur switch
                {
                    SatisTuru.BirinciSatis => dosya.Satis1Tarihi,
                    SatisTuru.IkinciSatis => dosya.Satis2Tarihi,
                    _ => DateTime.Today
                };
                return (tur, tarih);
            }
            return null;
        }

        // Satış Sonuçlarını Gir'in tek sayfasında gösterilen bir satır: bir dosya ve o
        // dosya için SonrakiAdim'in bulduğu (şu an sonuç girilmeye uygun) satış türü/tarihi.
        public class BekleyenSatir
        {
            public Dosya Dosya { get; set; } = null!;
            public SatisTuru Tur { get; set; }
            public DateTime Tarih { get; set; }
        }

        // GET: /Satis - Tüm satış türlerinde (1./2. Satış, Pazarlık, 6183/86) sonucu
        // bekleyen TÜM dosyaları, önceden tür/tarih seçmeye gerek kalmadan tek bir listede
        // gösterir. İhale tarihi henüz gelmemiş 1./2. Satış kayıtları (ileri tarihli) henüz
        // sonucu girilemeyeceğinden listeye alınmaz (bkz. SonucGir'deki aynı kural).
        public async Task<IActionResult> Index()
        {
            var aktifDosyalar = await _db.Dosyalar.Include(d => d.Satislar)
                .Where(d => d.Durum == DosyaDurumu.Kayitli || d.Durum == DosyaDurumu.SatisaCikti)
                .ToListAsync();

            var bugun = DateTime.Today;
            var satirlar = aktifDosyalar
                .Select(d => (Dosya: d, Adim: SonrakiAdim(d)))
                .Where(x => x.Adim.HasValue && x.Adim.Value.tarih.Date <= bugun)
                .Select(x => new BekleyenSatir { Dosya = x.Dosya, Tur = x.Adim!.Value.tur, Tarih = x.Adim.Value.tarih.Date })
                .OrderBy(x => x.Tarih).ThenBy(x => x.Dosya.DosyaNo)
                .ToList();

            return View(satirlar);
        }

        // GET: /Satis/Listele?tur=..&tarih=.. - Adım 2: seçilen tür/tarihte ihaleye giren araçlar.
        public async Task<IActionResult> Listele(SatisTuru tur, DateTime tarih)
        {
            var tarihGunu = tarih.Date;

            // Dallanma mantığı (Dosya.Asama) SQL'e çevrilemediğinden, aktif dosyalar belleğe
            // alınıp orada süzülür (veri hacmi bu iş için küçüktür - tek bir tapu/icra dairesi).
            var aktifDosyalar = await _db.Dosyalar.Include(d => d.Satislar)
                .Where(d => d.Durum == DosyaDurumu.Kayitli || d.Durum == DosyaDurumu.SatisaCikti)
                .ToListAsync();

            List<Dosya> bekleyenler;
            if (BeklenenAsama.TryGetValue(tur, out var beklenen))
            {
                bekleyenler = aktifDosyalar.Where(d => d.Asama == beklenen).ToList();
                // 1. ve 2. Satış planlanan ihale tarihiyle eşleşmeli; Pazarlık ve 6183/86 Tek
                // Satış tarihten bağımsız olarak o ana kadar bekleyen tüm dosyaları gösterir.
                if (tur == SatisTuru.BirinciSatis) bekleyenler = bekleyenler.Where(d => d.Satis1Tarihi.Date == tarihGunu).ToList();
                if (tur == SatisTuru.IkinciSatis) bekleyenler = bekleyenler.Where(d => d.Satis2Tarihi.Date == tarihGunu).ToList();
            }
            else
            {
                bekleyenler = new List<Dosya>();
            }
            bekleyenler = bekleyenler.OrderBy(d => d.DosyaNo).ToList();

            // Bu tür/tarih için daha önce (bu oturumda veya önceden) girilmiş sonuçlar - geri bildirim amaçlı.
            var sonuclananlar = await _db.Satislar
                .Include(s => s.Dosya)
                .Where(s => s.SatisTuru == tur && s.SatisTarihi.Date == tarihGunu)
                .OrderByDescending(s => s.Id)
                .ToListAsync();

            ViewBag.Tur = tur;
            ViewBag.Tarih = tarihGunu;
            ViewBag.Sonuclananlar = sonuclananlar;
            return View(bekleyenler);
        }

        // Türün resmi belgelerde kullanılan adı (ör. "1. SATIŞ").
        private static string TurAdiBuyuk(SatisTuru tur) => tur switch
        {
            SatisTuru.BirinciSatis => "1. SATIŞ",
            SatisTuru.IkinciSatis => "2. SATIŞ",
            SatisTuru.Pazarlik => "PAZARLIK",
            SatisTuru.Madde6183_86 => "6183/86 MAD.",
            _ => tur.ToString()
        };

        private async Task<List<Satis>> SonucListesiGetir(SatisTuru tur, DateTime tarih)
        {
            var tarihGunu = tarih.Date;
            return await _db.Satislar
                .Include(s => s.Dosya)
                .Where(s => s.SatisTuru == tur && s.SatisTarihi.Date == tarihGunu)
                .OrderBy(s => s.Dosya!.DosyaNo)
                .ToListAsync();
        }

        // GET: /Satis/Liste?tur=..&tarih=.. - Resmi "Satış Listesi" yazdırma/PDF çıktısı.
        public async Task<IActionResult> Liste(SatisTuru tur, DateTime tarih)
        {
            var liste = await SonucListesiGetir(tur, tarih);
            ViewBag.Tur = tur;
            ViewBag.Tarih = tarih.Date;
            ViewBag.TurAdiBuyuk = TurAdiBuyuk(tur);
            return View(liste);
        }

        // "Satış Listesi" çıktısını Excel olarak indirir.
        public async Task<IActionResult> ListeExcelIndir(SatisTuru tur, DateTime tarih)
        {
            var liste = await SonucListesiGetir(tur, tarih);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Satis Listesi");
            string[] baslik = { "Sıra No", "Dosya No", "Vergi Dairesi", "Plaka", "Model", "Markası/Cinsi", "KDV", "Muammen Bedel", "(%) 75", "(%) 40", "Teminat", "Satış Sonucu", "Satış Bedeli", "SB/MB %" };
            ws.Range(1, 1, 1, baslik.Length).Merge().Value = "ANKARA DEFTERDARLIĞI";
            ws.Range(2, 1, 2, baslik.Length).Merge().Value = $"{TurAdiBuyuk(tur)} LİSTESİ  {tarih.Date:dd.MM.yyyy}";
            ws.Range(1, 1, 2, baslik.Length).Style.Font.Bold = true;
            ws.Range(1, 1, 2, baslik.Length).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            var basSatir = 4;
            for (int i = 0; i < baslik.Length; i++) ws.Cell(basSatir, i + 1).Value = baslik[i];
            ExcelStilYardimcisi.BaslikSatiriniStille(ws, basSatir, baslik.Length);

            var satir = basSatir + 1;
            var sira = 1;
            decimal muhammenToplam = 0m;
            decimal satisBedeliToplam = 0m;
            foreach (var s in liste)
            {
                var d = s.Dosya!;
                muhammenToplam += d.MuhammenBedel;
                satisBedeliToplam += s.SatisBedeli ?? 0m;
                ws.Cell(satir, 1).Value = sira++;
                ws.Cell(satir, 2).Value = d.DosyaNo;
                ws.Cell(satir, 3).Value = d.VergiDairesiAdi;
                ws.Cell(satir, 4).Value = d.Plaka;
                ws.Cell(satir, 5).Value = d.ModelYili;
                ws.Cell(satir, 6).Value = $"{d.AracMarkasi} / {d.AracTipi} ({d.AracCinsi})";
                ws.Cell(satir, 7).Value = $"%{d.KdvOrani}";
                ws.Cell(satir, 8).Value = d.MuhammenBedel;
                ws.Cell(satir, 9).Value = d.MuhammenBedel * 0.75m;
                ws.Cell(satir, 10).Value = d.MuhammenBedel * 0.40m;
                ws.Cell(satir, 11).Value = d.Teminat;
                ws.Cell(satir, 12).Value = $"{s.SatisTuruGorunen} {s.SonucGorunen}";
                ws.Cell(satir, 13).Value = s.SatisBedeli;
                ws.Cell(satir, 14).Value = s.SatisBedeli.HasValue && d.MuhammenBedel != 0
                    ? $"%{(s.SatisBedeli.Value / d.MuhammenBedel * 100m):N2}"
                    : "";
                satir++;
            }

            var sonVeriSatiri = satir - 1;
            ExcelStilYardimcisi.VeriAlaniniStille(ws, basSatir + 1, sonVeriSatiri, baslik.Length);
            foreach (var sutun in new[] { 8, 9, 10, 11, 13 })
                ExcelStilYardimcisi.ParaSutunuBicimle(ws, sutun, basSatir + 1, sonVeriSatiri);

            if (liste.Count > 0)
            {
                ws.Range(basSatir, 1, sonVeriSatiri, baslik.Length).SetAutoFilter();
                ws.Cell(satir, 7).Value = "TOPLAM";
                ws.Cell(satir, 8).Value = muhammenToplam;
                ws.Cell(satir, 8).Style.NumberFormat.Format = "#,##0.00";
                ws.Cell(satir, 13).Value = satisBedeliToplam;
                ws.Cell(satir, 13).Style.NumberFormat.Format = "#,##0.00";
                ExcelStilYardimcisi.ToplamSatiriniStille(ws, satir, baslik.Length);
            }
            ExcelStilYardimcisi.SayfayiHazirla(ws, donacakSatirSayisi: basSatir);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            var dosyaAdi = $"SatisListesi_{TurAdiBuyuk(tur).Replace("/", "-").Replace(" ", "")}_{tarih.Date:yyyyMMdd}.xlsx";
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", dosyaAdi);
        }

        // GET: /Satis/SonucGir?dosyaId=..&tur=..&tarih=.. - seçilen aracın sonucunu girme formu.
        public async Task<IActionResult> SonucGir(int dosyaId, SatisTuru tur, DateTime tarih)
        {
            var dosya = await _db.Dosyalar.Include(d => d.Satislar).FirstOrDefaultAsync(d => d.Id == dosyaId);
            if (dosya == null) return NotFound();

            if (!TurGecerliMi(dosya, tur))
            {
                TempData["Hata"] = "Bu dosya için bu satış türünde sonuç girişi şu an uygun değil (sonuç zaten girilmiş olabilir veya bir önceki aşama tamamlanmamış).";
                return RedirectToAction(nameof(Index));
            }

            // Otopark/çekici gibi maliyet alanları ve bunların hesaplaması artık bu
            // ekranda değil, satış "Satıldı" olarak kaydedildikten sonra "Alıcı Ödeme
            // Bilgileri" ekranında giriliyor/hesaplanıyor (bkz. AliciOdemeController.Gir).
            var satis = new Satis
            {
                DosyaId = dosyaId,
                SatisTuru = tur,
                SatisTarihi = tarih.Date
            };

            ViewBag.Dosya = dosya;
            return View(satis);
        }

        // POST: /Satis/SonucGir
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SonucGir(Satis satis)
        {
            var dosya = await _db.Dosyalar.Include(d => d.Satislar).FirstOrDefaultAsync(d => d.Id == satis.DosyaId);
            if (dosya == null) return NotFound();

            if (satis.SatisSonucu == SatisSonucu.AliciCikmadi)
            {
                satis.SatisBedeli = null;
            }

            if (!TurGecerliMi(dosya, satis.SatisTuru))
            {
                TempData["Hata"] = "Bu dosya için bu satış türünde sonuç girişi şu an uygun değil (sonuç zaten girilmiş olabilir veya bir önceki aşama tamamlanmamış).";
                return RedirectToAction(nameof(Index));
            }

            // İhale günü henüz gelmeden sonucu girilemez (ör. ileri bir tarihe tıklanıp
            // yanlışlıkla erken sonuç kaydedilmesin diye).
            if (satis.SatisTarihi.Date > DateTime.Today)
            {
                TempData["Hata"] = $"{satis.SatisTarihi:dd.MM.yyyy} tarihi henüz gelmedi; bir satışın sonucu, ihale tarihinden önce girilemez.";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Dosya = dosya;
                return View(satis);
            }

            _db.Satislar.Add(satis);

            // Araç satıldıysa dosya PASİF'e düşer (Durum = Satıldı); alıcı çıkmadıysa dosya
            // AKTİF kalır (Durum = Satışta) ki bir sonraki aşamaya (2. Satış / Pazarlık / 6183-86) geçilebilsin.
            dosya.Durum = satis.SatisSonucu == SatisSonucu.Satildi
                ? DosyaDurumu.Satildi
                : DosyaDurumu.SatisaCikti;

            await _db.SaveChangesAsync();
            TempData["Basari"] = $"{dosya.DosyaNo} nolu dosya için satış sonucu kaydedildi.";
            return RedirectToAction(nameof(Index));
        }

        // Dosya Detayı ekranındaki "Satış Bilgisi Gir" butonu buraya yönlenir; dosyanın şu anki
        // aşamasını otomatik tespit edip doğrudan SonucGir formuna yönlendirir.
        public async Task<IActionResult> DosyaIcinYonlendir(int dosyaId)
        {
            var dosya = await _db.Dosyalar.Include(d => d.Satislar).FirstOrDefaultAsync(d => d.Id == dosyaId);
            if (dosya == null) return NotFound();

            var adim = SonrakiAdim(dosya);
            if (adim == null)
            {
                TempData["Hata"] = "Bu dosya için girilecek yeni bir satış sonucu bulunmuyor.";
                return RedirectToAction("Details", "Dosya", new { id = dosyaId });
            }
            return RedirectToAction(nameof(SonucGir), new { dosyaId, tur = adim.Value.tur, tarih = adim.Value.tarih });
        }

        // GET: /Satis/DosyaNoIleGit?dosyaNo=.. - Satış Sonuçlarını Gir ana ekranındaki "Dosya No ile
        // Git" kısayolu. Memur ihalenin tam tarihini/türünü hatırlamasa bile, sadece dosya no
        // yazarak doğrudan o dosyanın sırada bekleyen satış sonucu formuna gidebilir (bkz.
        // DosyaIcinYonlendir - aynı mantığı dosya no üzerinden çağırır).
        public async Task<IActionResult> DosyaNoIleGit(string dosyaNo)
        {
            dosyaNo = (dosyaNo ?? string.Empty).Trim();
            var dosya = await _db.Dosyalar.FirstOrDefaultAsync(d => d.DosyaNo == dosyaNo);
            if (dosya == null)
            {
                TempData["Hata"] = $"\"{dosyaNo}\" numaralı dosya bulunamadı.";
                return RedirectToAction(nameof(Index));
            }
            return RedirectToAction(nameof(DosyaIcinYonlendir), new { dosyaId = dosya.Id });
        }

        public async Task<IActionResult> Edit(int id)
        {
            var satis = await _db.Satislar.Include(s => s.Dosya).FirstOrDefaultAsync(s => s.Id == id);
            if (satis == null) return NotFound();
            ViewBag.Dosya = satis.Dosya;
            return View(satis);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Satis guncel)
        {
            var satis = await _db.Satislar.Include(s => s.Dosya).FirstOrDefaultAsync(s => s.Id == id);
            if (satis == null) return NotFound();

            if (guncel.SatisSonucu == SatisSonucu.AliciCikmadi)
            {
                guncel.SatisBedeli = null;
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Dosya = satis.Dosya;
                return View(guncel);
            }

            satis.SatisTuru = guncel.SatisTuru;
            satis.SatisTarihi = guncel.SatisTarihi;
            satis.SatisSonucu = guncel.SatisSonucu;
            satis.SatisBedeli = guncel.SatisBedeli;
            satis.AliciTCKN = guncel.AliciTCKN;
            satis.AliciVKN = guncel.AliciVKN;
            satis.AliciAdiSoyadi = guncel.AliciAdiSoyadi;
            satis.Adres = guncel.Adres;
            // OtoparkaGirisTarihi bu formda yok (Kayıt İşlemleri'nde / Alıcı Ödeme Bilgileri'nde
            // giriliyor) - burada üzerine yazılmıyor ki mevcut değeri silinmesin.

            if (satis.Dosya != null)
            {
                satis.Dosya.Durum = satis.SatisSonucu == SatisSonucu.Satildi
                    ? DosyaDurumu.Satildi
                    : DosyaDurumu.SatisaCikti;
            }

            await _db.SaveChangesAsync();
            TempData["Basari"] = "Satış bilgileri güncellendi.";
            return RedirectToAction("Details", "Dosya", new { id = satis.DosyaId });
        }
    }
}
