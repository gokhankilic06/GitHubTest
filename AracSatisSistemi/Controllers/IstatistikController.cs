using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using ClosedXML.Excel;

namespace AracSatisSistemi.Controllers
{
    // İSTATİSTİK ekranı: tüm dosya/satış kayıtlarının yıl, ay, tarih aralığı, satış türü,
    // satış sonucu, dosya durumu ve vergi dairesine göre filtrelenebildiği; filtrelenen
    // kayıtlar üzerinden toplam/ortalama tutarlar ile yıl/tür/sonuç bazlı kırılımların
    // otomatik hesaplandığı tek ekran.
    public class IstatistikController : Controller
    {
        private readonly AppDbContext _db;
        public IstatistikController(AppDbContext db) => _db = db;

        public class Satir
        {
            public int DosyaId { get; set; }
            public string DosyaNo { get; set; } = string.Empty;
            public string Plaka { get; set; } = string.Empty;
            public string AracCinsi { get; set; } = string.Empty;
            public string AracMarkasi { get; set; } = string.Empty;
            public string AdiSoyadiUnvani { get; set; } = string.Empty;
            public string VergiDairesiAdi { get; set; } = string.Empty;
            public string AlacakliVergiDairesi { get; set; } = string.Empty;
            public string Il { get; set; } = string.Empty;
            public string? OtoparkAdi { get; set; }
            public DateTime KayitTarihi { get; set; }
            public decimal MuhammenBedel { get; set; }
            public DosyaDurumu Durum { get; set; }
            public string DurumGorunen { get; set; } = string.Empty;
            public SatisTuru? SatisTuru { get; set; }
            public DateTime? SatisTarihi { get; set; }
            public SatisSonucu? SatisSonucu { get; set; }
            public decimal? SatisBedeli { get; set; }
            public decimal KdvTutari { get; set; }
            public decimal DvTutari { get; set; }
            public decimal OtoparkTutari { get; set; }
            public decimal CekiciTutari { get; set; }
            public decimal ToplamTutar { get; set; }

            public string SatisTuruGorunen => SatisTuru switch
            {
                AracSatisSistemi.Models.SatisTuru.BirinciSatis => "1. Satış",
                AracSatisSistemi.Models.SatisTuru.IkinciSatis => "2. Satış",
                AracSatisSistemi.Models.SatisTuru.Pazarlik => "Pazarlık",
                AracSatisSistemi.Models.SatisTuru.Madde6183_86 => "6183/86 Mad.",
                _ => "-"
            };
            public string SonucGorunen => SatisSonucu switch
            {
                AracSatisSistemi.Models.SatisSonucu.Satildi => "Satıldı",
                AracSatisSistemi.Models.SatisSonucu.AliciCikmadi => "Alıcı Çıkmadı",
                AracSatisSistemi.Models.SatisSonucu.AliciIslemYapmadi => "Alıcı İşlem Yapmadı",
                _ => "-"
            };
        }

        public class Kirilim
        {
            public string Etiket { get; set; } = string.Empty;
            public int DosyaSayisi { get; set; }
            public int SatisSayisi { get; set; }
            public int SatilanSayisi { get; set; }
            public decimal ToplamSatisBedeli { get; set; }
        }

        public class IstatistikModeli
        {
            public List<Satir> Satirlar { get; set; } = new();

            public int ToplamDosyaSayisi { get; set; }
            public int ToplamSatisKaydiSayisi { get; set; }
            public int SatilanSayisi { get; set; }
            public int AliciCikmadiSayisi { get; set; }
            public int AliciIslemYapmadiSayisi { get; set; }
            public decimal ToplamSatisBedeli { get; set; }
            public decimal OrtalamaSatisBedeli { get; set; }
            public decimal ToplamKdv { get; set; }
            public decimal ToplamDv { get; set; }
            public decimal ToplamOtopark { get; set; }
            public decimal ToplamCekici { get; set; }
            public decimal ToplamBirinciSatisBedeli { get; set; }
            public decimal ToplamIkinciSatisBedeli { get; set; }
            public decimal ToplamPazarlikBedeli { get; set; }

            // Satış bedeli + KDV + damga vergisi + otopark ücretinin toplamı - ekranda
            // ayrı ayrı gösterilen bu dört kalemin hepsini kapsayan tek bir "toplam ödenen
            // tutar" özet kartı için.
            public decimal ToplamOdenenTutar => ToplamSatisBedeli + ToplamKdv + ToplamDv + ToplamOtopark;

            public List<Kirilim> YilKirilimi { get; set; } = new();
            public List<Kirilim> SatisTuruKirilimi { get; set; } = new();
            public List<Kirilim> SonucKirilimi { get; set; } = new();
            public List<Kirilim> VergiDairesiKirilimi { get; set; } = new();
            public List<Kirilim> IlKirilimi { get; set; } = new();
            public List<Kirilim> AracCinsiKirilimi { get; set; } = new();
            public List<Kirilim> AracMarkasiKirilimi { get; set; } = new();
        }

        private async Task<List<Satir>> FiltreliListeGetir(
            int? yil, int? ay, DateTime? baslangic, DateTime? bitis,
            SatisTuru? satisTuru, SatisSonucu? satisSonucu, DosyaDurumu? durum, string? vergiDairesi,
            string? alacakliVergiDairesi, string? il, string? aracCinsi, string? aracMarkasi,
            string? otoparkAdi, string? dosyaNo, string? plaka)
        {
            var sorgu =
                from d in _db.Dosyalar
                join s in _db.Satislar on d.Id equals s.DosyaId into satislar
                from s in satislar.DefaultIfEmpty()
                select new { d, s };

            if (yil.HasValue)
                sorgu = sorgu.Where(x => x.d.KayitTarihi.Year == yil.Value || (x.s != null && x.s.SatisTarihi.Year == yil.Value));
            if (ay.HasValue)
                sorgu = sorgu.Where(x => x.d.KayitTarihi.Month == ay.Value || (x.s != null && x.s.SatisTarihi.Month == ay.Value));
            if (baslangic.HasValue)
                sorgu = sorgu.Where(x => x.s != null && x.s.SatisTarihi.Date >= baslangic.Value.Date);
            if (bitis.HasValue)
                sorgu = sorgu.Where(x => x.s != null && x.s.SatisTarihi.Date <= bitis.Value.Date);
            if (satisTuru.HasValue)
                sorgu = sorgu.Where(x => x.s != null && x.s.SatisTuru == satisTuru.Value);
            if (satisSonucu.HasValue)
                sorgu = sorgu.Where(x => x.s != null && x.s.SatisSonucu == satisSonucu.Value);
            if (durum.HasValue)
                sorgu = sorgu.Where(x => x.d.Durum == durum.Value);
            if (!string.IsNullOrWhiteSpace(vergiDairesi))
                sorgu = sorgu.Where(x => x.d.VergiDairesiAdi == vergiDairesi);
            if (!string.IsNullOrWhiteSpace(alacakliVergiDairesi))
                sorgu = sorgu.Where(x => x.d.AlacakliVergiDairesi == alacakliVergiDairesi);
            if (!string.IsNullOrWhiteSpace(aracCinsi))
                sorgu = sorgu.Where(x => x.d.AracCinsi == aracCinsi);
            if (!string.IsNullOrWhiteSpace(aracMarkasi))
                sorgu = sorgu.Where(x => x.d.AracMarkasi == aracMarkasi);
            if (!string.IsNullOrWhiteSpace(otoparkAdi))
                sorgu = sorgu.Where(x => x.d.OtoparkAdi == otoparkAdi);
            if (!string.IsNullOrWhiteSpace(dosyaNo))
                sorgu = sorgu.Where(x => x.d.DosyaNo.Contains(dosyaNo));
            if (!string.IsNullOrWhiteSpace(plaka))
                sorgu = sorgu.Where(x => x.d.Plaka.Contains(plaka));
            if (!string.IsNullOrWhiteSpace(il))
            {
                var ilVergiDaireleri = await _db.VergiDaireleri.Where(v => v.Sehir == il).Select(v => v.Ad).ToListAsync();
                sorgu = sorgu.Where(x => ilVergiDaireleri.Contains(x.d.VergiDairesiAdi));
            }

            var genelAyar = await _db.GenelAyarlar.FirstOrDefaultAsync() ?? new GenelAyar();
            var kategoriSozlugu = await _db.AracCinsleri.ToDictionaryAsync(c => c.Ad, c => c.OtoparkKategorisi);
            var sehirSozlugu = (await _db.VergiDaireleri.ToListAsync())
                .GroupBy(v => v.Ad).ToDictionary(g => g.Key, g => g.First().Sehir);

            var liste = await sorgu
                .OrderByDescending(x => x.d.DosyaNo)
                .ThenByDescending(x => x.s != null ? x.s.SatisTarihi : (DateTime?)null)
                .ToListAsync();

            return liste.Select(x =>
            {
                var satisBedeli = x.s?.SatisBedeli;
                var kdv = satisBedeli.HasValue ? Math.Round(satisBedeli.Value * x.d.KdvOrani / 100m, 2) : 0m;
                var dv = satisBedeli.HasValue ? Math.Round(satisBedeli.Value * x.d.DamgaVergisiOrani / 1000m, 2) : 0m;
                var otopark = x.s != null
                    ? OtoparkHesaplayici.GercekOtoparkUcreti(x.s, x.d.AracCinsi, kategoriSozlugu, genelAyar, x.d.CekiciVar, x.d.OtoparkKategorisiOverride)
                    : 0m;
                var cekici = x.s != null
                    ? (x.s.CekiciBedeli ?? (x.d.CekiciVar
                        ? genelAyar.CekiciUcreti(x.d.OtoparkKategorisiOverride ?? (kategoriSozlugu.TryGetValue(x.d.AracCinsi, out var k0) ? k0 : OtoparkAracKategorisi.KucukArac))
                        : 0m))
                    : 0m;
                var toplam = (satisBedeli ?? 0m) + kdv + dv;

                return new Satir
                {
                    DosyaId = x.d.Id,
                    DosyaNo = x.d.DosyaNo,
                    Plaka = x.d.Plaka,
                    AracCinsi = x.d.AracCinsi,
                    AracMarkasi = x.d.AracMarkasi,
                    AdiSoyadiUnvani = x.d.AdiSoyadiUnvani,
                    VergiDairesiAdi = x.d.VergiDairesiAdi,
                    AlacakliVergiDairesi = x.d.AlacakliVergiDairesi,
                    Il = sehirSozlugu.TryGetValue(x.d.VergiDairesiAdi, out var sehir) ? sehir : "-",
                    OtoparkAdi = x.d.OtoparkAdi,
                    KayitTarihi = x.d.KayitTarihi,
                    MuhammenBedel = x.d.MuhammenBedel,
                    Durum = x.d.Durum,
                    DurumGorunen = x.d.DurumGorunenAd,
                    SatisTuru = x.s?.SatisTuru,
                    SatisTarihi = x.s?.SatisTarihi,
                    SatisSonucu = x.s?.SatisSonucu,
                    SatisBedeli = satisBedeli,
                    KdvTutari = kdv,
                    DvTutari = dv,
                    OtoparkTutari = otopark,
                    CekiciTutari = cekici,
                    ToplamTutar = toplam
                };
            }).ToList();
        }

        private static IstatistikModeli ModeliOlustur(List<Satir> satirlar)
        {
            var satilanlar = satirlar.Where(s => s.SatisSonucu == SatisSonucu.Satildi).ToList();

            var model = new IstatistikModeli
            {
                Satirlar = satirlar,
                ToplamDosyaSayisi = satirlar.Select(s => s.DosyaId).Distinct().Count(),
                ToplamSatisKaydiSayisi = satirlar.Count(s => s.SatisTuru.HasValue),
                SatilanSayisi = satilanlar.Count,
                AliciCikmadiSayisi = satirlar.Count(s => s.SatisSonucu == SatisSonucu.AliciCikmadi),
                AliciIslemYapmadiSayisi = satirlar.Count(s => s.SatisSonucu == SatisSonucu.AliciIslemYapmadi),
                ToplamSatisBedeli = satilanlar.Sum(s => s.SatisBedeli ?? 0m),
                ToplamKdv = satilanlar.Sum(s => s.KdvTutari),
                ToplamDv = satilanlar.Sum(s => s.DvTutari),
                ToplamOtopark = satilanlar.Sum(s => s.OtoparkTutari),
                ToplamCekici = satilanlar.Sum(s => s.CekiciTutari),
                ToplamBirinciSatisBedeli = satilanlar.Where(s => s.SatisTuru == SatisTuru.BirinciSatis).Sum(s => s.SatisBedeli ?? 0m),
                ToplamIkinciSatisBedeli = satilanlar.Where(s => s.SatisTuru == SatisTuru.IkinciSatis).Sum(s => s.SatisBedeli ?? 0m),
                ToplamPazarlikBedeli = satilanlar.Where(s => s.SatisTuru == SatisTuru.Pazarlik).Sum(s => s.SatisBedeli ?? 0m)
            };
            model.OrtalamaSatisBedeli = satilanlar.Count > 0 ? Math.Round(model.ToplamSatisBedeli / satilanlar.Count, 2) : 0m;

            model.YilKirilimi = satirlar
                .Select(s => s.SatisTarihi?.Year ?? s.KayitTarihi.Year)
                .Distinct()
                .OrderByDescending(y => y)
                .Select(yil => new Kirilim
                {
                    Etiket = yil.ToString(),
                    DosyaSayisi = satirlar.Where(s => (s.SatisTarihi?.Year ?? s.KayitTarihi.Year) == yil).Select(s => s.DosyaId).Distinct().Count(),
                    SatisSayisi = satirlar.Count(s => (s.SatisTarihi?.Year ?? s.KayitTarihi.Year) == yil && s.SatisTuru.HasValue),
                    SatilanSayisi = satirlar.Count(s => (s.SatisTarihi?.Year ?? s.KayitTarihi.Year) == yil && s.SatisSonucu == SatisSonucu.Satildi),
                    ToplamSatisBedeli = satirlar.Where(s => (s.SatisTarihi?.Year ?? s.KayitTarihi.Year) == yil && s.SatisSonucu == SatisSonucu.Satildi).Sum(s => s.SatisBedeli ?? 0m)
                }).ToList();

            model.SatisTuruKirilimi = satirlar
                .Where(s => s.SatisTuru.HasValue)
                .GroupBy(s => s.SatisTuru!.Value)
                .Select(g => new Kirilim
                {
                    Etiket = g.First().SatisTuruGorunen,
                    DosyaSayisi = g.Select(s => s.DosyaId).Distinct().Count(),
                    SatisSayisi = g.Count(),
                    SatilanSayisi = g.Count(s => s.SatisSonucu == SatisSonucu.Satildi),
                    ToplamSatisBedeli = g.Where(s => s.SatisSonucu == SatisSonucu.Satildi).Sum(s => s.SatisBedeli ?? 0m)
                }).ToList();

            model.SonucKirilimi = satirlar
                .Where(s => s.SatisSonucu.HasValue)
                .GroupBy(s => s.SatisSonucu!.Value)
                .Select(g => new Kirilim
                {
                    Etiket = g.First().SonucGorunen,
                    DosyaSayisi = g.Select(s => s.DosyaId).Distinct().Count(),
                    SatisSayisi = g.Count(),
                    SatilanSayisi = g.Count(s => s.SatisSonucu == SatisSonucu.Satildi),
                    ToplamSatisBedeli = g.Where(s => s.SatisSonucu == SatisSonucu.Satildi).Sum(s => s.SatisBedeli ?? 0m)
                }).ToList();

            model.VergiDairesiKirilimi = satirlar
                .GroupBy(s => s.VergiDairesiAdi)
                .Select(g => new Kirilim
                {
                    Etiket = g.Key,
                    DosyaSayisi = g.Select(s => s.DosyaId).Distinct().Count(),
                    SatisSayisi = g.Count(s => s.SatisTuru.HasValue),
                    SatilanSayisi = g.Count(s => s.SatisSonucu == SatisSonucu.Satildi),
                    ToplamSatisBedeli = g.Where(s => s.SatisSonucu == SatisSonucu.Satildi).Sum(s => s.SatisBedeli ?? 0m)
                })
                .OrderByDescending(k => k.DosyaSayisi)
                .ToList();

            model.IlKirilimi = satirlar
                .GroupBy(s => s.Il)
                .Select(g => new Kirilim
                {
                    Etiket = g.Key,
                    DosyaSayisi = g.Select(s => s.DosyaId).Distinct().Count(),
                    SatisSayisi = g.Count(s => s.SatisTuru.HasValue),
                    SatilanSayisi = g.Count(s => s.SatisSonucu == SatisSonucu.Satildi),
                    ToplamSatisBedeli = g.Where(s => s.SatisSonucu == SatisSonucu.Satildi).Sum(s => s.SatisBedeli ?? 0m)
                })
                .OrderByDescending(k => k.DosyaSayisi)
                .ToList();

            model.AracCinsiKirilimi = satirlar
                .GroupBy(s => s.AracCinsi)
                .Select(g => new Kirilim
                {
                    Etiket = g.Key,
                    DosyaSayisi = g.Select(s => s.DosyaId).Distinct().Count(),
                    SatisSayisi = g.Count(s => s.SatisTuru.HasValue),
                    SatilanSayisi = g.Count(s => s.SatisSonucu == SatisSonucu.Satildi),
                    ToplamSatisBedeli = g.Where(s => s.SatisSonucu == SatisSonucu.Satildi).Sum(s => s.SatisBedeli ?? 0m)
                })
                .OrderByDescending(k => k.DosyaSayisi)
                .ToList();

            model.AracMarkasiKirilimi = satirlar
                .GroupBy(s => s.AracMarkasi)
                .Select(g => new Kirilim
                {
                    Etiket = g.Key,
                    DosyaSayisi = g.Select(s => s.DosyaId).Distinct().Count(),
                    SatisSayisi = g.Count(s => s.SatisTuru.HasValue),
                    SatilanSayisi = g.Count(s => s.SatisSonucu == SatisSonucu.Satildi),
                    ToplamSatisBedeli = g.Where(s => s.SatisSonucu == SatisSonucu.Satildi).Sum(s => s.SatisBedeli ?? 0m)
                })
                .OrderByDescending(k => k.DosyaSayisi)
                .Take(15)
                .ToList();

            return model;
        }

        public async Task<IActionResult> Index(
            int? yil, int? ay, DateTime? baslangic, DateTime? bitis,
            SatisTuru? satisTuru, SatisSonucu? satisSonucu, DosyaDurumu? durum, string? vergiDairesi,
            string? alacakliVergiDairesi, string? il, string? aracCinsi, string? aracMarkasi,
            string? otoparkAdi, string? dosyaNo, string? plaka)
        {
            var satirlar = await FiltreliListeGetir(yil, ay, baslangic, bitis, satisTuru, satisSonucu, durum, vergiDairesi,
                alacakliVergiDairesi, il, aracCinsi, aracMarkasi, otoparkAdi, dosyaNo, plaka);
            var model = ModeliOlustur(satirlar);

            ViewBag.Yil = yil;
            ViewBag.Ay = ay;
            ViewBag.Baslangic = baslangic?.ToString("yyyy-MM-dd");
            ViewBag.Bitis = bitis?.ToString("yyyy-MM-dd");
            ViewBag.SatisTuru = satisTuru;
            ViewBag.SatisSonucu = satisSonucu;
            ViewBag.Durum = durum;
            ViewBag.VergiDairesi = vergiDairesi;
            ViewBag.AlacakliVergiDairesi = alacakliVergiDairesi;
            ViewBag.Il = il;
            ViewBag.AracCinsi = aracCinsi;
            ViewBag.AracMarkasi = aracMarkasi;
            ViewBag.OtoparkAdi = otoparkAdi;
            ViewBag.DosyaNo = dosyaNo;
            ViewBag.Plaka = plaka;

            var yillar = await _db.Dosyalar.Select(d => d.KayitTarihi.Year)
                .Union(_db.Satislar.Select(s => s.SatisTarihi.Year))
                .Distinct().OrderByDescending(y => y).ToListAsync();
            ViewBag.Yillar = yillar;
            ViewBag.VergiDaireleriListesi = await _db.Dosyalar.OrderBy(d => d.VergiDairesiAdi).Select(d => d.VergiDairesiAdi).Distinct().ToListAsync();
            ViewBag.AlacakliVergiDaireleriListesi = await _db.Dosyalar.OrderBy(d => d.AlacakliVergiDairesi).Select(d => d.AlacakliVergiDairesi).Distinct().ToListAsync();
            ViewBag.IllerListesi = await _db.VergiDaireleri.OrderBy(v => v.Sehir).Select(v => v.Sehir).Distinct().ToListAsync();
            ViewBag.AracCinsleriListesi = await _db.Dosyalar.OrderBy(d => d.AracCinsi).Select(d => d.AracCinsi).Distinct().ToListAsync();
            ViewBag.AracMarkalariListesi = await _db.Dosyalar.OrderBy(d => d.AracMarkasi).Select(d => d.AracMarkasi).Distinct().ToListAsync();
            ViewBag.OtoparklarListesi = await _db.Dosyalar.Where(d => d.OtoparkAdi != null).OrderBy(d => d.OtoparkAdi).Select(d => d.OtoparkAdi).Distinct().ToListAsync();

            return View(model);
        }

        public async Task<IActionResult> ExcelIndir(
            int? yil, int? ay, DateTime? baslangic, DateTime? bitis,
            SatisTuru? satisTuru, SatisSonucu? satisSonucu, DosyaDurumu? durum, string? vergiDairesi,
            string? alacakliVergiDairesi, string? il, string? aracCinsi, string? aracMarkasi,
            string? otoparkAdi, string? dosyaNo, string? plaka)
        {
            var satirlar = await FiltreliListeGetir(yil, ay, baslangic, bitis, satisTuru, satisSonucu, durum, vergiDairesi,
                alacakliVergiDairesi, il, aracCinsi, aracMarkasi, otoparkAdi, dosyaNo, plaka);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("İstatistik");
            string[] baslik = { "Dosya No", "Plaka", "Cinsi", "Markası", "Adı Soyadı/Ünvanı", "Vergi Dairesi", "Alacaklı Vergi Dairesi", "İl", "Durum",
                "Satış Türü", "Satış Tarihi", "Sonuç", "Satış Bedeli", "KDV", "Damga Vergisi", "Otopark", "Toplam Tutar" };
            for (int i = 0; i < baslik.Length; i++) ws.Cell(1, i + 1).Value = baslik[i];

            var satir = 2;
            foreach (var s in satirlar)
            {
                ws.Cell(satir, 1).Value = s.DosyaNo;
                ws.Cell(satir, 2).Value = s.Plaka;
                ws.Cell(satir, 3).Value = s.AracCinsi;
                ws.Cell(satir, 4).Value = s.AracMarkasi;
                ws.Cell(satir, 5).Value = s.AdiSoyadiUnvani;
                ws.Cell(satir, 6).Value = s.VergiDairesiAdi;
                ws.Cell(satir, 7).Value = s.AlacakliVergiDairesi;
                ws.Cell(satir, 8).Value = s.Il;
                ws.Cell(satir, 9).Value = s.DurumGorunen;
                ws.Cell(satir, 10).Value = s.SatisTuruGorunen;
                ws.Cell(satir, 11).Value = s.SatisTarihi?.ToString("dd.MM.yyyy") ?? "";
                ws.Cell(satir, 12).Value = s.SonucGorunen;
                ws.Cell(satir, 13).Value = s.SatisBedeli;
                ws.Cell(satir, 14).Value = s.KdvTutari;
                ws.Cell(satir, 15).Value = s.DvTutari;
                ws.Cell(satir, 16).Value = s.OtoparkTutari;
                ws.Cell(satir, 17).Value = s.ToplamTutar;
                satir++;
            }
            ws.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Istatistik_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx");
        }

        // ==================== AYLIK VERGİ DAİRESİ İSTATİSTİĞİ ====================
        // "2026/HAZİRAN AYI SATIŞ İSTATİSTİĞİ" tarzı, seçilen ay/yıl için vergi dairesi
        // bazında satır satır dökülen özet rapor. Yukarıdaki filtreli dosya/satış listesinden
        // farklı olarak burada her vergi dairesi TEK bir satırda, dönem akışının aşamalarına
        // (devir -> gelen -> iptal -> satışa sunulan -> satış sonucu -> pazarlığa kalan) göre
        // kırılmış adet/tutar toplamlarıyla gösterilir.
        public class AylikDonemSatiri
        {
            public string VergiDairesiAdi { get; set; } = string.Empty;
            public int DevirPazarlikAdet { get; set; }
            public decimal DevirPazarlikMuhBedel { get; set; }
            public int BuDonemGelenAdet { get; set; }
            public decimal BuDonemGelenMuhBedel { get; set; }
            public int BuDonemIptalAdet { get; set; }
            public decimal BuDonemIptalMuhBedel { get; set; }
            public int SatisaSunulanAdet { get; set; }
            public decimal SatisaSunulanMuhBedel { get; set; }
            public int IhaleliSatisAdet { get; set; }
            public decimal IhaleliSatisMuhBedel { get; set; }
            public int PazarlikSonucuSatisAdet { get; set; }
            public decimal PazarlikSonucuSatisMuhBedel { get; set; }
            public decimal ToplamSatisBedeli { get; set; }
            public decimal ToplamKdv { get; set; }
            public decimal ToplamDv { get; set; }
            public int PazarligaKalanAdet { get; set; }
            public decimal PazarligaKalanMuhBedel { get; set; }
        }

        // Bir dosyanın, kesimTarihi itibarıyla "Pazarlık Bekliyor" havuzunda olup olmadığını
        // belirler - Dosya.Asama'nın PazarlikBekliyor dalının bire bir aynısı, tek farkla:
        // sadece kesimTarihi'nden önce/o gün girilmiş satış kayıtları dikkate alınır ve süre
        // kontrolünde DateTime.Today yerine kesimTarihi kullanılır. Böylece geçmiş bir ayın
        // başında/sonunda o dosyanın pazarlıkta olup olmadığı geriye dönük hesaplanabilir
        // (Asama özelliğinin kendisi her zaman "bugün itibarıyla"nı verir, geçmişi veremez).
        private static bool PazarlikBekliyorMu(List<Satis> tumSatislar, DateTime kesimTarihi)
        {
            var satislar = tumSatislar.Where(s => s.SatisTarihi.Date <= kesimTarihi.Date).ToList();
            var birinci = satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.BirinciSatis);
            if (birinci == null) return false;
            var ikinci = satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.IkinciSatis);
            if (ikinci == null) return false;
            if (birinci.SatisSonucu == SatisSonucu.AliciIslemYapmadi) return false;
            if (ikinci.SatisSonucu != SatisSonucu.AliciCikmadi) return false;

            var pazarlikDenemeleri = satislar.Where(s => s.SatisTuru == SatisTuru.Pazarlik).OrderBy(s => s.Id).ToList();
            var sonPazarlik = pazarlikDenemeleri.LastOrDefault();
            if (sonPazarlik == null) return true;
            if (sonPazarlik.SatisSonucu != SatisSonucu.AliciCikmadi) return false; // Satıldı ya da Alıcı İşlem Yapmadı: havuzdan çıkmış

            var sonTarih = pazarlikDenemeleri.First().SatisTarihi.AddMonths(6).AddDays(15);
            return !(kesimTarihi.Date > sonTarih.Date);
        }

        // "ay" = dönemin BİTTİĞİ ay; donemAySayisi = 1 ise tek ay (eski davranış), 2/3/4/6/12
        // ise o ay dahil geriye doğru o kadar ayı kapsayan bir aralık (ör. ay=Aralık,
        // donemAySayisi=3 ise Ekim-Kasım-Aralık birlikte).
        private static (DateTime Baslangic, DateTime Bitis) DonemAraligiHesapla(int yil, int ay, int donemAySayisi)
        {
            var bitisAyiBaslangic = new DateTime(yil, ay, 1);
            var bitis = bitisAyiBaslangic.AddMonths(1).AddDays(-1);
            var baslangic = bitisAyiBaslangic.AddMonths(-(donemAySayisi - 1));
            return (baslangic, bitis);
        }

        private static string DonemBasligi(DateTime baslangic, DateTime bitis, int donemAySayisi)
        {
            var trTR = new System.Globalization.CultureInfo("tr-TR");
            if (donemAySayisi == 1)
            {
                var ayAdi = trTR.DateTimeFormat.GetMonthName(bitis.Month).ToUpper(trTR);
                return $"{bitis.Year}/{ayAdi} AYI SATIŞ İSTATİSTİĞİ";
            }
            var baslangicAdi = trTR.DateTimeFormat.GetMonthName(baslangic.Month).ToUpper(trTR);
            var bitisAdi = trTR.DateTimeFormat.GetMonthName(bitis.Month).ToUpper(trTR);
            return $"{baslangicAdi} {baslangic.Year} - {bitisAdi} {bitis.Year} ({donemAySayisi} AYLIK) SATIŞ İSTATİSTİĞİ";
        }

        // Bu sistemdeki dosyaların "Vergi Dairesi Adı" alanı (bkz. DosyaController.Create -
        // ViewBag.AnkaraVergiDaireleri) yalnızca Ankara'daki vergi dairelerinden seçilebildiği
        // için, vergi dairesi bazında dökülen raporların satır listesi de bu sabit kümeden
        // gelir - böylece henüz hiç dosyası olmayan bir Ankara vergi dairesi de (ör. Akyurt)
        // sıfır değerlerle listede görünür, tıpkı elle tutulan kâğıt tablolardaki gibi.
        private async Task<List<string>> AnkaraVergiDaireleriListesi()
        {
            return await _db.VergiDaireleri.Where(v => v.Sehir == "Ankara").OrderBy(v => v.Ad).Select(v => v.Ad).ToListAsync();
        }

        private async Task<List<AylikDonemSatiri>> AylikRaporVerisiGetir(DateTime donemBaslangic, DateTime donemBitis)
        {
            var oncekiGunSonu = donemBaslangic.AddDays(-1);

            var dosyalar = await _db.Dosyalar.Include(d => d.Satislar).Include(d => d.IptalIade).ToListAsync();
            var vergiDaireleriSirali = await AnkaraVergiDaireleriListesi();

            var sonuc = new List<AylikDonemSatiri>();
            foreach (var vd in vergiDaireleriSirali)
            {
                var satir = new AylikDonemSatiri { VergiDairesiAdi = vd };
                foreach (var d in dosyalar.Where(d => d.VergiDairesiAdi == vd))
                {
                    var tumSatislar = d.Satislar;

                    if (PazarlikBekliyorMu(tumSatislar, oncekiGunSonu))
                    {
                        satir.DevirPazarlikAdet++;
                        satir.DevirPazarlikMuhBedel += d.MuhammenBedel;
                    }

                    if (d.KayitTarihi.Date >= donemBaslangic.Date && d.KayitTarihi.Date <= donemBitis.Date)
                    {
                        satir.BuDonemGelenAdet++;
                        satir.BuDonemGelenMuhBedel += d.MuhammenBedel;
                    }

                    var iptalTarihi = d.IptalIade?.IptalYaziTarihi;
                    if (d.Durum == DosyaDurumu.IptalEdildi && iptalTarihi.HasValue
                        && iptalTarihi.Value.Date >= donemBaslangic.Date && iptalTarihi.Value.Date <= donemBitis.Date)
                    {
                        satir.BuDonemIptalAdet++;
                        satir.BuDonemIptalMuhBedel += d.MuhammenBedel;
                    }

                    var buDonemIhaleDenemeleri = tumSatislar.Where(s =>
                        (s.SatisTuru == SatisTuru.BirinciSatis || s.SatisTuru == SatisTuru.IkinciSatis) &&
                        s.SatisTarihi.Date >= donemBaslangic.Date && s.SatisTarihi.Date <= donemBitis.Date).ToList();
                    if (buDonemIhaleDenemeleri.Count > 0)
                    {
                        satir.SatisaSunulanAdet++;
                        satir.SatisaSunulanMuhBedel += d.MuhammenBedel;

                        var satilanIhale = buDonemIhaleDenemeleri.FirstOrDefault(s => s.SatisSonucu == SatisSonucu.Satildi);
                        if (satilanIhale != null)
                        {
                            satir.IhaleliSatisAdet++;
                            satir.IhaleliSatisMuhBedel += d.MuhammenBedel;
                            satir.ToplamSatisBedeli += satilanIhale.SatisBedeli ?? 0m;
                            satir.ToplamKdv += Math.Round((satilanIhale.SatisBedeli ?? 0m) * d.KdvOrani / 100m, 2);
                            satir.ToplamDv += Math.Round((satilanIhale.SatisBedeli ?? 0m) * d.DamgaVergisiOrani / 1000m, 2);
                        }
                    }

                    // Pazarlık ve 6183/86 Tek Satış: ikisi de ihalesiz (doğrudan) satış sonucu
                    // olduğundan ve fotoğraftaki örnekte ayrı bir "6183/86" sütunu bulunmadığından
                    // "Pazarlık Sonucu Yapılan Satış" bu ikisini birlikte kapsar.
                    var buDonemPazarlikSatisi = tumSatislar.FirstOrDefault(s =>
                        (s.SatisTuru == SatisTuru.Pazarlik || s.SatisTuru == SatisTuru.Madde6183_86) &&
                        s.SatisSonucu == SatisSonucu.Satildi &&
                        s.SatisTarihi.Date >= donemBaslangic.Date && s.SatisTarihi.Date <= donemBitis.Date);
                    if (buDonemPazarlikSatisi != null)
                    {
                        satir.PazarlikSonucuSatisAdet++;
                        satir.PazarlikSonucuSatisMuhBedel += d.MuhammenBedel;
                        satir.ToplamSatisBedeli += buDonemPazarlikSatisi.SatisBedeli ?? 0m;
                        satir.ToplamKdv += Math.Round((buDonemPazarlikSatisi.SatisBedeli ?? 0m) * d.KdvOrani / 100m, 2);
                        satir.ToplamDv += Math.Round((buDonemPazarlikSatisi.SatisBedeli ?? 0m) * d.DamgaVergisiOrani / 1000m, 2);
                    }

                    if (PazarlikBekliyorMu(tumSatislar, donemBitis))
                    {
                        satir.PazarligaKalanAdet++;
                        satir.PazarligaKalanMuhBedel += d.MuhammenBedel;
                    }
                }
                sonuc.Add(satir);
            }

            return sonuc;
        }

        public async Task<IActionResult> Aylik(int? yil, int? ay, int donemAySayisi = 1)
        {
            var bugun = DateTime.Today;
            var seciliYil = yil ?? bugun.Year;
            var seciliAy = ay ?? bugun.Month;
            var (donemBaslangic, donemBitis) = DonemAraligiHesapla(seciliYil, seciliAy, donemAySayisi);

            var satirlar = await AylikRaporVerisiGetir(donemBaslangic, donemBitis);

            ViewBag.Yil = seciliYil;
            ViewBag.Ay = seciliAy;
            ViewBag.DonemAySayisi = donemAySayisi;
            ViewBag.DonemBasligi = DonemBasligi(donemBaslangic, donemBitis, donemAySayisi);
            var yillar = await _db.Dosyalar.Select(d => d.KayitTarihi.Year)
                .Union(_db.Satislar.Select(s => s.SatisTarihi.Year))
                .Union(new[] { bugun.Year })
                .Distinct().OrderByDescending(y => y).ToListAsync();
            ViewBag.Yillar = yillar;

            return View(satirlar);
        }

        public async Task<IActionResult> AylikExcelIndir(int yil, int ay, int donemAySayisi = 1)
        {
            var (donemBaslangic, donemBitis) = DonemAraligiHesapla(yil, ay, donemAySayisi);
            var satirlar = await AylikRaporVerisiGetir(donemBaslangic, donemBitis);
            var baslik = DonemBasligi(donemBaslangic, donemBitis, donemAySayisi);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Aylık İstatistik");

            ws.Range(1, 1, 1, 18).Merge().Value = baslik;
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 14;
            ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            (string Baslik, int Sutun)[] gruplar =
            {
                ("DEVİR PAZARLIK", 2), ("BU DÖNEM GELEN", 2), ("BU DÖNEM İPTAL", 2),
                ("SATIŞA SUNULAN", 2), ("İHALELİ SATIŞLAR", 2), ("PAZARLIK SONUCU YAPILAN SATIŞ", 2),
                ("BU DÖNEM TOPLAM SATIŞLAR", 3), ("PAZARLIĞA KALAN", 2)
            };
            ws.Cell(2, 1).Value = "VERGİ DAİRESİ";
            ws.Range(2, 1, 3, 1).Merge();
            var sutun = 2;
            foreach (var (grupBasligi, adet) in gruplar)
            {
                ws.Range(2, sutun, 2, sutun + adet - 1).Merge().Value = grupBasligi;
                if (adet == 3)
                {
                    ws.Cell(3, sutun).Value = "SATIŞ BEDELİ";
                    ws.Cell(3, sutun + 1).Value = "KDV";
                    ws.Cell(3, sutun + 2).Value = "D.V";
                }
                else
                {
                    ws.Cell(3, sutun).Value = "ADET";
                    ws.Cell(3, sutun + 1).Value = "MUH.BEDEL";
                }
                sutun += adet;
            }
            var basliklarAlani = ws.Range(2, 1, 3, 18);
            basliklarAlani.Style.Font.Bold = true;
            basliklarAlani.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            basliklarAlani.Style.Alignment.WrapText = true;
            basliklarAlani.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            basliklarAlani.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            var satirNo = 4;
            void SatirYaz(AylikDonemSatiri s, bool kalin)
            {
                ws.Cell(satirNo, 1).Value = s.VergiDairesiAdi;
                ws.Cell(satirNo, 2).Value = s.DevirPazarlikAdet;
                ws.Cell(satirNo, 3).Value = s.DevirPazarlikMuhBedel;
                ws.Cell(satirNo, 4).Value = s.BuDonemGelenAdet;
                ws.Cell(satirNo, 5).Value = s.BuDonemGelenMuhBedel;
                ws.Cell(satirNo, 6).Value = s.BuDonemIptalAdet;
                ws.Cell(satirNo, 7).Value = s.BuDonemIptalMuhBedel;
                ws.Cell(satirNo, 8).Value = s.SatisaSunulanAdet;
                ws.Cell(satirNo, 9).Value = s.SatisaSunulanMuhBedel;
                ws.Cell(satirNo, 10).Value = s.IhaleliSatisAdet;
                ws.Cell(satirNo, 11).Value = s.IhaleliSatisMuhBedel;
                ws.Cell(satirNo, 12).Value = s.PazarlikSonucuSatisAdet;
                ws.Cell(satirNo, 13).Value = s.PazarlikSonucuSatisMuhBedel;
                ws.Cell(satirNo, 14).Value = s.ToplamSatisBedeli;
                ws.Cell(satirNo, 15).Value = s.ToplamKdv;
                ws.Cell(satirNo, 16).Value = s.ToplamDv;
                ws.Cell(satirNo, 17).Value = s.PazarligaKalanAdet;
                ws.Cell(satirNo, 18).Value = s.PazarligaKalanMuhBedel;
                for (int c = 2; c <= 18; c++)
                    if (c != 2 && c != 4 && c != 6 && c != 8 && c != 10 && c != 12 && c != 17)
                        ws.Cell(satirNo, c).Style.NumberFormat.Format = "#,##0.00";
                var satirAlani = ws.Range(satirNo, 1, satirNo, 18);
                satirAlani.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                satirAlani.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                if (kalin) satirAlani.Style.Font.Bold = true;
                satirNo++;
            }

            foreach (var s in satirlar) SatirYaz(s, false);

            var toplam = new AylikDonemSatiri
            {
                VergiDairesiAdi = "TOPLAM",
                DevirPazarlikAdet = satirlar.Sum(s => s.DevirPazarlikAdet),
                DevirPazarlikMuhBedel = satirlar.Sum(s => s.DevirPazarlikMuhBedel),
                BuDonemGelenAdet = satirlar.Sum(s => s.BuDonemGelenAdet),
                BuDonemGelenMuhBedel = satirlar.Sum(s => s.BuDonemGelenMuhBedel),
                BuDonemIptalAdet = satirlar.Sum(s => s.BuDonemIptalAdet),
                BuDonemIptalMuhBedel = satirlar.Sum(s => s.BuDonemIptalMuhBedel),
                SatisaSunulanAdet = satirlar.Sum(s => s.SatisaSunulanAdet),
                SatisaSunulanMuhBedel = satirlar.Sum(s => s.SatisaSunulanMuhBedel),
                IhaleliSatisAdet = satirlar.Sum(s => s.IhaleliSatisAdet),
                IhaleliSatisMuhBedel = satirlar.Sum(s => s.IhaleliSatisMuhBedel),
                PazarlikSonucuSatisAdet = satirlar.Sum(s => s.PazarlikSonucuSatisAdet),
                PazarlikSonucuSatisMuhBedel = satirlar.Sum(s => s.PazarlikSonucuSatisMuhBedel),
                ToplamSatisBedeli = satirlar.Sum(s => s.ToplamSatisBedeli),
                ToplamKdv = satirlar.Sum(s => s.ToplamKdv),
                ToplamDv = satirlar.Sum(s => s.ToplamDv),
                PazarligaKalanAdet = satirlar.Sum(s => s.PazarligaKalanAdet),
                PazarligaKalanMuhBedel = satirlar.Sum(s => s.PazarligaKalanMuhBedel)
            };
            SatirYaz(toplam, true);

            ws.Columns().AdjustToContents();
            ws.SheetView.FreezeRows(3);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"AylikIstatistik_{donemBaslangic:yyyyMM}_{donemBitis:yyyyMM}.xlsx");
        }

        // ==================== YILLIK GENEL SATIŞ İSTATİSTİK TABLOSU ====================
        // "VERGİ DAİRESİ BAZINDA 2025 YILI GENEL SATIŞ İSTATİSTİK TABLOSU" tarzı, daha sade
        // bir yıllık özet: her vergi dairesi için o yıl SATILMIŞ (SatisSonucu=Satıldı) araç
        // sayısı, "V.D. Adına" (dosyanın Alacaklı Vergi Dairesi'nin kendisi olduğu, yani
        // kendi borçlusu için sattığı) ve "Niyabeten" (Alacaklı Vergi Dairesi FARKLI bir
        // vergi dairesi olduğu, yani o vergi dairesi ADINA niyabeten satış yaptığı) olarak
        // ikiye ayrılır.
        public class YillikOzetSatiri
        {
            public string VergiDairesiAdi { get; set; } = string.Empty;
            public int VDAdinaAdet { get; set; }
            public int NiyabetenAdet { get; set; }
            public int AracSayisi => VDAdinaAdet + NiyabetenAdet;
            public decimal SatisTutari { get; set; }
        }

        // Alacaklı Vergi Dairesi boş bırakılmışsa (bu alan zorunlu değildir) "kendi adına"
        // sayılır - niyabeten olduğu yalnızca AYRI ve dolu bir vergi dairesi girildiğinde
        // kesinleşir.
        private static bool NiyabetenMi(Dosya d) =>
            !string.IsNullOrWhiteSpace(d.AlacakliVergiDairesi) && d.AlacakliVergiDairesi != d.VergiDairesiAdi;

        private async Task<List<YillikOzetSatiri>> YillikOzetVerisiGetir(int yil)
        {
            var dosyalar = await _db.Dosyalar.Include(d => d.Satislar).ToListAsync();
            var vergiDaireleriSirali = await AnkaraVergiDaireleriListesi();

            var sonuc = new List<YillikOzetSatiri>();
            foreach (var vd in vergiDaireleriSirali)
            {
                var satir = new YillikOzetSatiri { VergiDairesiAdi = vd };
                foreach (var d in dosyalar.Where(d => d.VergiDairesiAdi == vd))
                {
                    var satisKaydi = d.Satislar.FirstOrDefault(s => s.SatisSonucu == SatisSonucu.Satildi && s.SatisTarihi.Year == yil);
                    if (satisKaydi == null) continue;

                    if (NiyabetenMi(d)) satir.NiyabetenAdet++; else satir.VDAdinaAdet++;
                    satir.SatisTutari += satisKaydi.SatisBedeli ?? 0m;
                }
                sonuc.Add(satir);
            }
            return sonuc;
        }

        public async Task<IActionResult> Yillik(int? yil)
        {
            var seciliYil = yil ?? DateTime.Today.Year;
            var satirlar = await YillikOzetVerisiGetir(seciliYil);

            ViewBag.Yil = seciliYil;
            var yillar = await _db.Dosyalar.Select(d => d.KayitTarihi.Year)
                .Union(_db.Satislar.Select(s => s.SatisTarihi.Year))
                .Union(new[] { DateTime.Today.Year })
                .Distinct().OrderByDescending(y => y).ToListAsync();
            ViewBag.Yillar = yillar;

            return View(satirlar);
        }

        public async Task<IActionResult> YillikExcelIndir(int yil)
        {
            var satirlar = await YillikOzetVerisiGetir(yil);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Yıllık Özet");

            ws.Range(1, 1, 1, 5).Merge().Value = $"VERGİ DAİRESİ BAZINDA {yil} YILI GENEL SATIŞ İSTATİSTİK TABLOSU";
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 14;
            ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ws.Cell(2, 1).Value = "VERGİ DAİRELERİ";
            ws.Cell(2, 2).Value = "V.D.ADINA";
            ws.Cell(2, 3).Value = "NİYABETEN";
            ws.Cell(2, 4).Value = "ARAÇ SAYISI";
            ws.Cell(2, 5).Value = "SATIŞ TUTARI";
            var basliklarAlani = ws.Range(2, 1, 2, 5);
            basliklarAlani.Style.Font.Bold = true;
            basliklarAlani.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            basliklarAlani.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            basliklarAlani.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            var satirNo = 3;
            void SatirYaz(YillikOzetSatiri s, bool kalin)
            {
                ws.Cell(satirNo, 1).Value = s.VergiDairesiAdi;
                ws.Cell(satirNo, 2).Value = s.VDAdinaAdet;
                ws.Cell(satirNo, 3).Value = s.NiyabetenAdet;
                ws.Cell(satirNo, 4).Value = s.AracSayisi;
                ws.Cell(satirNo, 5).Value = s.SatisTutari;
                ws.Cell(satirNo, 5).Style.NumberFormat.Format = "#,##0.00";
                var satirAlani = ws.Range(satirNo, 1, satirNo, 5);
                satirAlani.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                satirAlani.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                if (kalin) satirAlani.Style.Font.Bold = true;
                satirNo++;
            }

            foreach (var s in satirlar) SatirYaz(s, false);

            var toplam = new YillikOzetSatiri
            {
                VergiDairesiAdi = "TOPLAM",
                VDAdinaAdet = satirlar.Sum(s => s.VDAdinaAdet),
                NiyabetenAdet = satirlar.Sum(s => s.NiyabetenAdet),
                SatisTutari = satirlar.Sum(s => s.SatisTutari)
            };
            SatirYaz(toplam, true);

            ws.Columns().AdjustToContents();
            ws.SheetView.FreezeRows(2);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"YillikOzet_{yil}.xlsx");
        }

        // ==================== VERGİ DAİRESİ SATIŞ ORANLARI ====================
        // Yıllık özet tablosundaki "Araç Sayısı"nın sadeleştirilmiş hâli: her vergi dairesi
        // için sadece satış adedi ve bu adedin O YILKİ TOPLAM satış içindeki payı (oranı).
        // "V.D. Adına"/"Niyabeten" ayrımına girmeden, Yıllık Genel Satış İstatistiği'nden
        // tamamen ayrı, daha sade bir çıktı istendiği için ayrı bir ekran olarak eklendi.
        public class SatisOraniSatiri
        {
            public string VergiDairesiAdi { get; set; } = string.Empty;
            public int SatisAdedi { get; set; }
            public decimal SatisOrani { get; set; }
        }

        private async Task<List<SatisOraniSatiri>> SatisOraniVerisiGetir(int yil)
        {
            var yillikSatirlar = await YillikOzetVerisiGetir(yil);
            var toplamAdet = yillikSatirlar.Sum(s => s.AracSayisi);

            return yillikSatirlar.Select(s => new SatisOraniSatiri
            {
                VergiDairesiAdi = s.VergiDairesiAdi,
                SatisAdedi = s.AracSayisi,
                SatisOrani = toplamAdet > 0 ? Math.Round((decimal)s.AracSayisi / toplamAdet, 3) : 0m
            }).ToList();
        }

        public async Task<IActionResult> SatisOrani(int? yil)
        {
            var seciliYil = yil ?? DateTime.Today.Year;
            var satirlar = await SatisOraniVerisiGetir(seciliYil);

            ViewBag.Yil = seciliYil;
            var yillar = await _db.Dosyalar.Select(d => d.KayitTarihi.Year)
                .Union(_db.Satislar.Select(s => s.SatisTarihi.Year))
                .Union(new[] { DateTime.Today.Year })
                .Distinct().OrderByDescending(y => y).ToListAsync();
            ViewBag.Yillar = yillar;

            return View(satirlar);
        }

        public async Task<IActionResult> SatisOraniExcelIndir(int yil)
        {
            var satirlar = await SatisOraniVerisiGetir(yil);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Satış Oranları");

            ws.Range(1, 1, 1, 3).Merge().Value = $"VERGİ DAİRESİ BAZINDA {yil} YILI SATIŞ ORANI TABLOSU";
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 14;
            ws.Cell(1, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            ws.Cell(2, 1).Value = "VERGİ DAİRELERİ";
            ws.Cell(2, 2).Value = "SATIŞ ADEDİ";
            ws.Cell(2, 3).Value = "SATIŞ ORANI";
            var basliklarAlani = ws.Range(2, 1, 2, 3);
            basliklarAlani.Style.Font.Bold = true;
            basliklarAlani.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            basliklarAlani.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            basliklarAlani.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

            var satirNo = 3;
            void SatirYaz(SatisOraniSatiri s, bool kalin)
            {
                ws.Cell(satirNo, 1).Value = s.VergiDairesiAdi;
                ws.Cell(satirNo, 2).Value = s.SatisAdedi;
                ws.Cell(satirNo, 3).Value = s.SatisOrani;
                ws.Cell(satirNo, 3).Style.NumberFormat.Format = "0.000";
                var satirAlani = ws.Range(satirNo, 1, satirNo, 3);
                satirAlani.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                satirAlani.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                if (kalin) satirAlani.Style.Font.Bold = true;
                satirNo++;
            }

            foreach (var s in satirlar) SatirYaz(s, false);

            var toplam = new SatisOraniSatiri
            {
                VergiDairesiAdi = "TOPLAM",
                SatisAdedi = satirlar.Sum(s => s.SatisAdedi),
                SatisOrani = satirlar.Sum(s => s.SatisOrani)
            };
            SatirYaz(toplam, true);

            ws.Columns().AdjustToContents();
            ws.SheetView.FreezeRows(2);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"SatisOranlari_{yil}.xlsx");
        }
    }
}
