using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using AracSatisSistemi.Services;

namespace AracSatisSistemi.Controllers
{
    // "TÜM DETAY" ekranı: eski (Access tabanlı) sistemdeki "srg_Tüm_Detay" sorgusunun bu
    // uygulamadaki karşılığı. Her satış denemesini (1./2. Satış, Pazarlık, 6183/86 - her
    // dosya için birden fazla satır olabilir) dosya, komisyon ve mali hesaplama bilgileriyle
    // birleştirip tek, çok sütunlu bir dökümde gösterir. Sütun sayısı çok yüksek olduğundan
    // (eski sistemdeki "tüm detay" mantığına sadık kalmak için) ekranda yatay kaydırmalı
    // tablo + Excel-stili filtre/sıralama, indirmede ise Excel kullanılır; tek sayfaya
    // sığmayacak genişlikte olduğu için Yazdır/PDF çıktısı burada sunulmaz.
    public class TumDetayController : Controller
    {
        private readonly AppDbContext _db;
        public TumDetayController(AppDbContext db) => _db = db;

        public class Satir
        {
            // ---- DOSYA BİLGİLERİ ----
            public int DosyaId { get; set; }
            public string DosyaNo { get; set; } = string.Empty;
            public string VergiDairesiAdi { get; set; } = string.Empty;
            public string AlacakliVergiDairesi { get; set; } = string.Empty;
            public string? VergiKimlikNumarasi { get; set; }
            public string? TCKimlikNumarasi { get; set; }
            public string AdiSoyadiUnvani { get; set; } = string.Empty;
            public string Plaka { get; set; } = string.Empty;
            public string AracCinsi { get; set; } = string.Empty;
            public string AracMarkasi { get; set; } = string.Empty;
            public string? AracTipi { get; set; }
            public int ModelYili { get; set; }
            public string? Renk { get; set; }
            public decimal MuhammenBedel { get; set; }
            public int KdvOrani { get; set; }
            public decimal DamgaVergisiOrani { get; set; }
            public string? OtoparkAdi { get; set; }
            public string DosyaDurumuGorunen { get; set; } = string.Empty;

            // ---- SATIŞ / KOMİSYON BİLGİLERİ ----
            public string SatisTuruGorunen { get; set; } = string.Empty;
            public DateTime SatisTarihi { get; set; }
            public TimeSpan? SatisSaati { get; set; }
            public string? KomisyonBaskani { get; set; }
            public string? KomisyonUye1 { get; set; }
            public string? KomisyonUye2 { get; set; }
            public string? KomisyonUye3 { get; set; }
            public string SonucGorunen { get; set; } = string.Empty;
            public decimal? SatisBedeli { get; set; }
            public string? AliciVKN { get; set; }
            public string? AliciTCKN { get; set; }
            public string? AliciAdiSoyadi { get; set; }
            public string? AliciVekili { get; set; }
            public string? Adres { get; set; }
            public string? AliciTelefon { get; set; }
            public DateTime? VerilenSure { get; set; }

            // ---- MALİ HESAPLAMALAR ----
            public decimal? KdvTutari { get; set; }
            public decimal? DvTutari { get; set; }
            public decimal? ToplamTutar { get; set; }
            public decimal? SbMbYuzde { get; set; }
            public decimal MuhammenBedelYuzde75 { get; set; }
            public decimal MuhammenBedelYuzde50 { get; set; }
            public decimal MuhammenBedelYuzde40 { get; set; }
            public DateTime? OtoparkaGirisTarihi { get; set; }
            public int OtoparkGunSayisi { get; set; }
            public decimal OtoparkUcreti { get; set; }
            public decimal? CekiciBedeli { get; set; }
            public decimal OtoparkCekiciToplam { get; set; }
            public decimal? KalanTutar { get; set; }
        }

        private async Task<List<Satir>> ListeyiGetir(string? dosyaNo, string? plaka, string? vergiDairesi)
        {
            // IgnoreQueryFilters: silinen (Durum = Silindi) dosyalar global sorgu filtresiyle
            // (bkz. AppDbContext) normalde her yerde gizlenir, ama Tüm Detay bilerek istisna -
            // silinmiş olsa bile geçmişte yapılmış işlemler burada görünmeye devam eder.
            var sorgu = _db.Dosyalar.IgnoreQueryFilters().Include(d => d.Satislar).AsQueryable();
            if (!string.IsNullOrWhiteSpace(dosyaNo)) sorgu = sorgu.Where(d => d.DosyaNo == dosyaNo);
            if (!string.IsNullOrWhiteSpace(plaka)) sorgu = sorgu.Where(d => d.Plaka == plaka);
            if (!string.IsNullOrWhiteSpace(vergiDairesi)) sorgu = sorgu.Where(d => d.VergiDairesiAdi == vergiDairesi);
            var dosyalar = await sorgu.ToListAsync();

            var komisyonOturumlari = await _db.KomisyonOturumlari.ToListAsync();
            var genelAyar = await _db.GenelAyarlar.FirstOrDefaultAsync() ?? new GenelAyar();
            var kategoriSozlugu = await _db.AracCinsleri.ToDictionaryAsync(c => c.Ad, c => c.OtoparkKategorisi);

            var liste = new List<Satir>();
            foreach (var d in dosyalar)
            {
                foreach (var s in d.Satislar)
                {
                    var oturumlarAyniGunTur = komisyonOturumlari
                        .Where(k => k.SatisTuru == s.SatisTuru && k.SatisTarihi.Date == s.SatisTarihi.Date)
                        .ToList();
                    var secilenSaat = oturumlarAyniGunTur.Count > 0 ? oturumlarAyniGunTur[0].SatisSaati : (TimeSpan?)null;
                    var komisyon = IhaleTutanagiCozucu.KomisyonBilgisi(d, s.SatisTuru, s.SatisTarihi, oturumlarAyniGunTur, secilenSaat);

                    decimal? kdvTutari = null, dvTutari = null, toplamTutar = null, sbMbYuzde = null, kalanTutar = null;
                    decimal cekiciBedeli = s.CekiciBedeli ?? (d.CekiciVar ? genelAyar.CekiciUcreti(
                        d.OtoparkKategorisiOverride ?? (kategoriSozlugu.TryGetValue(d.AracCinsi, out var k0) ? k0 : OtoparkAracKategorisi.KucukArac)) : 0m);
                    var otoparkUcreti = OtoparkHesaplayici.GercekOtoparkUcreti(s, d.AracCinsi, kategoriSozlugu, genelAyar, d.CekiciVar, d.OtoparkKategorisiOverride);

                    if (s.SatisBedeli.HasValue)
                    {
                        kdvTutari = Math.Round(s.SatisBedeli.Value * d.KdvOrani / 100m, 2);
                        dvTutari = Math.Round(s.SatisBedeli.Value * d.DamgaVergisiOrani / 1000m, 2);
                        toplamTutar = s.SatisBedeli.Value + kdvTutari + dvTutari;
                        sbMbYuzde = d.MuhammenBedel > 0 ? Math.Round(s.SatisBedeli.Value / d.MuhammenBedel * 100m, 2) : null;
                        kalanTutar = s.SatisBedeli.Value - otoparkUcreti - cekiciBedeli;
                    }

                    liste.Add(new Satir
                    {
                        DosyaId = d.Id,
                        DosyaNo = d.DosyaNo,
                        VergiDairesiAdi = d.VergiDairesiAdi,
                        AlacakliVergiDairesi = d.AlacakliVergiDairesi,
                        VergiKimlikNumarasi = d.VergiKimlikNumarasi,
                        TCKimlikNumarasi = d.TCKimlikNumarasi,
                        AdiSoyadiUnvani = d.AdiSoyadiUnvani,
                        Plaka = d.Plaka,
                        AracCinsi = d.AracCinsi,
                        AracMarkasi = d.AracMarkasi,
                        AracTipi = d.AracTipi,
                        ModelYili = d.ModelYili,
                        Renk = d.Renk,
                        MuhammenBedel = d.MuhammenBedel,
                        KdvOrani = d.KdvOrani,
                        DamgaVergisiOrani = d.DamgaVergisiOrani,
                        OtoparkAdi = d.OtoparkAdi,
                        DosyaDurumuGorunen = DosyaDurumuMetni(d.Durum),

                        SatisTuruGorunen = s.SatisTuruGorunen,
                        SatisTarihi = s.SatisTarihi,
                        SatisSaati = komisyon.Saat,
                        KomisyonBaskani = komisyon.Baskan,
                        KomisyonUye1 = komisyon.Uye1,
                        KomisyonUye2 = komisyon.Uye2,
                        KomisyonUye3 = komisyon.Uye3,
                        SonucGorunen = s.SonucGorunen,
                        SatisBedeli = s.SatisBedeli,
                        AliciVKN = s.AliciVKN,
                        AliciTCKN = s.AliciTCKN,
                        AliciAdiSoyadi = s.AliciAdiSoyadi,
                        AliciVekili = s.AliciVekili,
                        Adres = s.Adres,
                        AliciTelefon = s.AliciTelefon,
                        VerilenSure = s.VerilenSure,

                        KdvTutari = kdvTutari,
                        DvTutari = dvTutari,
                        ToplamTutar = toplamTutar,
                        SbMbYuzde = sbMbYuzde,
                        MuhammenBedelYuzde75 = Math.Round(d.MuhammenBedel * 0.75m, 2),
                        MuhammenBedelYuzde50 = Math.Round(d.MuhammenBedel * 0.50m, 2),
                        MuhammenBedelYuzde40 = Math.Round(d.MuhammenBedel * 0.40m, 2),
                        OtoparkaGirisTarihi = s.OtoparkaGirisTarihi,
                        OtoparkGunSayisi = s.OtoparkGunSayisi,
                        OtoparkUcreti = otoparkUcreti,
                        // s.CekiciBedeli DEĞİL, yukarıdaki (varsayılan ücretle hesaplanmış) cekiciBedeli
                        // kullanılıyor - aksi halde Alıcı Ödeme Bilgileri ekranına hiç girilmemiş bir
                        // dosyada bu sütun "-" gösterirken, hemen yanındaki Otopark+Çekici Toplamı
                        // sütunu aynı tutarı sessizce zaten dahil ediyordu.
                        CekiciBedeli = cekiciBedeli,
                        OtoparkCekiciToplam = otoparkUcreti + cekiciBedeli,
                        KalanTutar = kalanTutar
                    });
                }
            }

            return liste
                .OrderByDescending(x => x.DosyaNo)
                .ThenBy(x => x.SatisTarihi)
                .ToList();
        }

        private static string DosyaDurumuMetni(DosyaDurumu durum) => durum switch
        {
            DosyaDurumu.Kayitli => "Kayıtlı",
            DosyaDurumu.SatisaCikti => "Satışa Çıktı",
            DosyaDurumu.Satildi => "Satıldı",
            DosyaDurumu.IptalEdildi => "İptal Edildi",
            DosyaDurumu.IadeEdildi => "İade Edildi",
            DosyaDurumu.Kapandi => "Kapandı",
            DosyaDurumu.AliciyaTerkEdildi => "Alıcıya Terk Edildi",
            DosyaDurumu.Silindi => "Silindi",
            _ => durum.ToString()
        };

        public async Task<IActionResult> Index(string? dosyaNo = null, string? plaka = null, string? vergiDairesi = null)
        {
            ViewBag.DosyaNo = dosyaNo;
            ViewBag.Plaka = plaka;
            ViewBag.VergiDairesi = vergiDairesi;
            ViewBag.DosyaNolar = await _db.Dosyalar.IgnoreQueryFilters().OrderByDescending(d => d.DosyaNo).Select(d => d.DosyaNo).ToListAsync();
            ViewBag.Plakalar = await _db.Dosyalar.IgnoreQueryFilters().OrderBy(d => d.Plaka).Select(d => d.Plaka).Distinct().ToListAsync();
            ViewBag.VergiDaireleriListesi = await _db.Dosyalar.IgnoreQueryFilters().OrderBy(d => d.VergiDairesiAdi).Select(d => d.VergiDairesiAdi).Distinct().ToListAsync();

            var veri = await ListeyiGetir(dosyaNo, plaka, vergiDairesi);
            return View(veri);
        }

        public async Task<IActionResult> ExcelIndir(string? dosyaNo = null, string? plaka = null, string? vergiDairesi = null)
        {
            var veri = await ListeyiGetir(dosyaNo, plaka, vergiDairesi);
            var trTR = new System.Globalization.CultureInfo("tr-TR");

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Tum_Detay");
            string[] baslik =
            {
                "Dosya No", "Vergi Dairesi", "Alacaklı Vergi Dairesi", "VKN", "TCKN", "Adı Soyadı/Ünvanı",
                "Plaka", "Cinsi", "Markası", "Tipi", "Model Yılı", "Renk",
                "Muhammen Bedel", "KDV Oranı (%)", "Damga V. Oranı (‰)", "Otopark Adı", "Dosya Durumu",
                "Satış Türü", "Satış Tarihi", "Satış Saati", "Komisyon Başkanı", "Üye 1", "Üye 2", "Üye 3",
                "Satış Sonucu", "Satış Bedeli", "Alıcı VKN", "Alıcı TCKN", "Alıcı Adı Soyadı", "Alıcı Vekili",
                "Alıcı Adresi", "Alıcı Telefonu", "Verilen Süre",
                "KDV Tutarı", "DV Tutarı", "Toplam Tutar", "SB/MB %",
                "M.Bedel %75", "M.Bedel %50", "M.Bedel %40",
                "Otoparka Giriş Tarihi", "Otopark Gün Sayısı", "Otopark Ücreti", "Çekici Bedeli",
                "Otopark+Çekici Toplamı", "Kalan Tutar"
            };
            for (int i = 0; i < baslik.Length; i++) ws.Cell(1, i + 1).Value = baslik[i];
            ExcelStilYardimcisi.BaslikSatiriniStille(ws, 1, baslik.Length);

            int r = 2;
            int[] paraSutunlari = { 13, 26, 34, 35, 36, 38, 39, 40, 42, 43, 44, 45 };
            foreach (var s in veri)
            {
                int c = 1;
                ws.Cell(r, c++).Value = s.DosyaNo;
                ws.Cell(r, c++).Value = s.VergiDairesiAdi;
                ws.Cell(r, c++).Value = s.AlacakliVergiDairesi;
                ws.Cell(r, c++).Value = s.VergiKimlikNumarasi;
                ws.Cell(r, c++).Value = s.TCKimlikNumarasi;
                ws.Cell(r, c++).Value = s.AdiSoyadiUnvani;
                ws.Cell(r, c++).Value = s.Plaka;
                ws.Cell(r, c++).Value = s.AracCinsi;
                ws.Cell(r, c++).Value = s.AracMarkasi;
                ws.Cell(r, c++).Value = s.AracTipi;
                ws.Cell(r, c++).Value = s.ModelYili;
                ws.Cell(r, c++).Value = s.Renk;
                ws.Cell(r, c++).Value = s.MuhammenBedel;
                ws.Cell(r, c++).Value = s.KdvOrani;
                ws.Cell(r, c++).Value = s.DamgaVergisiOrani;
                ws.Cell(r, c++).Value = s.OtoparkAdi;
                ws.Cell(r, c++).Value = s.DosyaDurumuGorunen;
                ws.Cell(r, c++).Value = s.SatisTuruGorunen;
                ws.Cell(r, c++).Value = s.SatisTarihi;
                ws.Cell(r, c++).Value = s.SatisSaati.HasValue ? DateTime.Today.Add(s.SatisSaati.Value).ToString("HH:mm", trTR) : "";
                ws.Cell(r, c++).Value = s.KomisyonBaskani;
                ws.Cell(r, c++).Value = s.KomisyonUye1;
                ws.Cell(r, c++).Value = s.KomisyonUye2;
                ws.Cell(r, c++).Value = s.KomisyonUye3;
                ws.Cell(r, c++).Value = s.SonucGorunen;
                ws.Cell(r, c++).Value = s.SatisBedeli;
                ws.Cell(r, c++).Value = s.AliciVKN;
                ws.Cell(r, c++).Value = s.AliciTCKN;
                ws.Cell(r, c++).Value = s.AliciAdiSoyadi;
                ws.Cell(r, c++).Value = s.AliciVekili;
                ws.Cell(r, c++).Value = s.Adres;
                ws.Cell(r, c++).Value = s.AliciTelefon;
                ws.Cell(r, c++).Value = s.VerilenSure;
                ws.Cell(r, c++).Value = s.KdvTutari;
                ws.Cell(r, c++).Value = s.DvTutari;
                ws.Cell(r, c++).Value = s.ToplamTutar;
                ws.Cell(r, c++).Value = s.SbMbYuzde;
                ws.Cell(r, c++).Value = s.MuhammenBedelYuzde75;
                ws.Cell(r, c++).Value = s.MuhammenBedelYuzde50;
                ws.Cell(r, c++).Value = s.MuhammenBedelYuzde40;
                ws.Cell(r, c++).Value = s.OtoparkaGirisTarihi;
                ws.Cell(r, c++).Value = s.OtoparkGunSayisi;
                ws.Cell(r, c++).Value = s.OtoparkUcreti;
                ws.Cell(r, c++).Value = s.CekiciBedeli;
                ws.Cell(r, c++).Value = s.OtoparkCekiciToplam;
                ws.Cell(r, c++).Value = s.KalanTutar;
                r++;
            }

            var sonVeriSatiri = r - 1;
            ExcelStilYardimcisi.VeriAlaniniStille(ws, 2, sonVeriSatiri, baslik.Length);
            foreach (var pc in paraSutunlari)
                ExcelStilYardimcisi.ParaSutunuBicimle(ws, pc, 2, sonVeriSatiri);

            if (sonVeriSatiri >= 2)
            {
                ws.Range(1, 1, sonVeriSatiri, baslik.Length).SetAutoFilter();
                ws.Cell(r, 1).Value = "TOPLAM";
                foreach (var pc in paraSutunlari)
                {
                    var hucre = ws.Cell(r, pc);
                    hucre.FormulaA1 = $"=SUM({ws.Cell(2, pc).Address}:{ws.Cell(sonVeriSatiri, pc).Address})";
                    hucre.Style.NumberFormat.Format = "#,##0.00";
                }
                ExcelStilYardimcisi.ToplamSatiriniStille(ws, r, baslik.Length);
            }
            ExcelStilYardimcisi.SayfayiHazirla(ws);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            var dosyaAdi = $"TumDetay_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", dosyaAdi);
        }
    }
}
