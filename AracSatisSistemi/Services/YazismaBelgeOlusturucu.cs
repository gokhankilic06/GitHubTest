using System.Globalization;
using System.Linq;
using AracSatisSistemi.Models;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace AracSatisSistemi.Services
{
    // Yazışma ekranındaki iki belge üretim butonu için Word (.docx) çıktısı oluşturur:
    // 1) "İç Yazışma" butonu, 2) "Üst Yazı" butonu. İkisi de başlık/hitap bloğu ve "İlgi"
    // satırı olmadan, yalnızca açılış cümlesi + gövde metninden oluşur.
    public static class YazismaBelgeOlusturucu
    {
        private static readonly CultureInfo TrTR = new("tr-TR");

        public static byte[] VergiDairesiYazisiOlustur(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar, decimal otoparkTutari, DateTime tahsilTarihi)
        {
            // Not: Belgede başlık (hitap/adres bloğu) ve "İlgi" satırı kasıtlı olarak yok -
            // yalnızca açılış cümlesi ve gövde metni kullanılır.
            var acilisParagraflari = new List<Paragraph>
            {
                Par(AcilisCumlesiDogrudan(dosya, satis, kdvTutari, dvTutari, toplamTutar), ilkSatirGirinti: 567)
            };

            return BelgeOlustur(acilisParagraflari, GovdeParagraflari(dosya, satis, kdvTutari, dvTutari, otoparkTutari, tahsilTarihi));
        }

        public static byte[] UstYaziOlustur(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar, decimal otoparkTutari, DateTime tahsilTarihi)
        {
            // Not: Belgede başlık (T.C./Gelir İdaresi Başkanlığı/hitap bloğu), "Sayı"/"Konu"
            // ve "İlgi" satırları kasıtlı olarak yok - yalnızca açılış cümlesi ve gövde metni
            // kullanılır.
            var acilisParagraflari = new List<Paragraph>
            {
                Par(AcilisCumlesiUstYazi(dosya, satis, kdvTutari, dvTutari, toplamTutar), ilkSatirGirinti: 567)
            };

            return BelgeOlustur(acilisParagraflari, GovdeParagraflari(dosya, satis, kdvTutari, dvTutari, otoparkTutari, tahsilTarihi));
        }

        // KEYS Şablon 2: 6183/86 Tek Satış Tarih Talep Yazısı. 1. ve/veya 2. Satış'ta (ya da
        // Pazarlık'ta) kazanılıp tamamlanmayan veya hiç alıcı çıkmayan bir ihale sonrası, araç
        // için vergi dairesinden 6183 sayılı Kanun Md. 86 uyarınca yeni bir (tek) satış tarihi
        // talep edilirken kullanılır (bkz. Dosya.Madde6183_86TalepIcinIlgiliSatis).
        public static byte[] Madde6183TekSatisTarihTalepYazisiOlustur(Dosya dosya, Satis ilgiliSatis, IReadOnlyList<DateTime> yillikIhaleTarihleri)
        {
            var (borcluNo, borcluNoTuru) = BorcluNo(dosya);
            var onceki = ilgiliSatis.SatisTarihi.ToString("dd.MM.yyyy", TrTR);
            var oncekiTur = ilgiliSatis.SatisTuruGorunen;

            string gelmeyenAliciCumlesi = ilgiliSatis.SatisSonucu == SatisSonucu.AliciIslemYapmadi
                ? $" İhaleyi kazanan {AliciBilgisi(ilgiliSatis)}, 6183 sayılı Kanun Md. 86 uyarınca verilen süre içinde işlemlerini tamamlamadığından,"
                : " Yapılan ihaleye hiçbir alıcı iştirak etmediğinden,";

            var acilis = $"Dairenizin {borcluNo} {borcluNoTuru} numarasında kayıtlı mükellefi {dosya.AdiSoyadiUnvani}'ya ait {dosya.Plaka} plakalı {dosya.ModelYili} model {dosya.AracMarkasi} marka araç için {onceki} tarihinde yapılan {oncekiTur} ihalesi sonuçsuz kalmıştır.{gelmeyenAliciCumlesi} araç 6183 sayılı Amme Alacaklarının Tahsil Usulü Hakkında Kanunun 86. maddesi uyarınca tek satışa çıkarılacaktır.";

            var takvimCumlesi = yillikIhaleTarihleri.Count > 0
                ? $"Bilgi için yıllık ihale takviminde tanımlı yaklaşan tarihler: {string.Join(", ", yillikIhaleTarihleri.Select(t => t.ToString("dd.MM.yyyy", TrTR)))}. Bu tarihlerden biri uygun görülebileceği gibi, dairenizce uygun görülecek başka bir tarih de belirlenebilir."
                : "Dairenizce uygun görülecek bir tarih ve saatin Müdürlüğümüze bildirilmesi";

            var govde = new List<Paragraph>
            {
                Bos(),
                Par($"Söz konusu aracın 6183/86 Tek Satış'ının yapılabilmesi için {takvimCumlesi} gerekmektedir.", ilkSatirGirinti: 567),
                Bos(),
                Par("Gereğinin yapılarak sonucundan Müdürlüğümüze bilgi verilmesini arz ederim.", ilkSatirGirinti: 567)
            };

            return BelgeOlustur(new List<Paragraph> { Par(acilis, ilkSatirGirinti: 567) }, govde);
        }

        // KEYS Şablon 3: Alıcıya Terk ve İhale Farkı Bildirim Yazısı. "Alıcıya Terk" işlemi
        // kaydedildiğinde ve/veya iki ihale arası (negatif) fark oluştuğunda, ilgili vergi
        // dairesine durumun ve tahsil edilmesi gereken tutarların bildirilmesi için kullanılır.
        public static byte[] AliciyaTerkVeFarkBildirimYazisiOlustur(Dosya dosya, IptalIade? iptalIade, (string KimdenTahsilEdilecek, decimal FarkTutari)? ihaleFarki)
        {
            var (borcluNo, borcluNoTuru) = BorcluNo(dosya);
            var paragraflar = new List<Paragraph>();

            var acilis = $"Dairenizin {borcluNo} {borcluNoTuru} numarasında kayıtlı mükellefi {dosya.AdiSoyadiUnvani}'ya ait {dosya.Plaka} plakalı {dosya.ModelYili} model {dosya.AracMarkasi} marka araca ilişkin aşağıdaki hususların bilgilerinize arz olunur.";
            paragraflar.Add(Par(acilis, ilkSatirGirinti: 567));
            paragraflar.Add(Bos());

            if (iptalIade != null && iptalIade.AliciyaTerkSecildi)
            {
                var terkAdi = iptalIade.TerkEdilenAdiSoyadi ?? "……………";
                var terkKimlik = iptalIade.TerkEdilenKimlikNo ?? "……………";
                var terkTutari = (iptalIade.TerkTutari ?? 0m).ToString("N2", TrTR);
                var terkTarihi = (iptalIade.TerkTarihi ?? DateTime.Today).ToString("dd.MM.yyyy", TrTR);
                paragraflar.Add(Par($"- Söz konusu araç, {iptalIade.TerkEdilenSatisTuru ?? "ihale"}yi kazanıp süresinde işlemlerini tamamlamayan {terkKimlik} vergi/T.C. kimlik numaralı {terkAdi}'ya, 6183 sayılı Kanunun 86. maddesi uyarınca {terkTarihi} tarihinde {terkTutari} TL bedel üzerinden resen (cebren) terk edilmiştir.", ilkSatirGirinti: 567));
            }

            if (ihaleFarki.HasValue)
            {
                var farkTutari = ihaleFarki.Value.FarkTutari.ToString("N2", TrTR);
                paragraflar.Add(Par($"- İlk ihale bedeli ile sonraki ihalede oluşan (daha düşük) bedel arasındaki {farkTutari} TL tutarındaki fark, 6183 sayılı Kanunun 86. maddesi uyarınca {ihaleFarki.Value.KimdenTahsilEdilecek}'dan tahsil edilmek üzere bildirilmiştir.", ilkSatirGirinti: 567));
            }

            paragraflar.Add(Bos());
            paragraflar.Add(Par("Gereğinin yapılarak sonucundan Müdürlüğümüze bilgi verilmesini arz ederim.", ilkSatirGirinti: 567));

            return BelgeOlustur(new List<Paragraph>(), paragraflar);
        }

        private static (string borcluNo, string borcluNoTuru) BorcluNo(Dosya dosya)
        {
            if (!string.IsNullOrWhiteSpace(dosya.TCKimlikNumarasi)) return (dosya.TCKimlikNumarasi!, "T.C. kimlik");
            if (!string.IsNullOrWhiteSpace(dosya.VergiKimlikNumarasi)) return (dosya.VergiKimlikNumarasi!, "vergi kimlik");
            return ("……………", "vergi kimlik");
        }

        private static string AliciBilgisi(Satis? satis)
        {
            var no = satis?.AliciVKN ?? satis?.AliciTCKN ?? "……………";
            var ad = satis?.AliciAdiSoyadi ?? "……………";
            var vekilEki = !string.IsNullOrWhiteSpace(satis?.AliciVekili) ? $" (Vek: {satis!.AliciVekili})" : "";
            return $"{no} vergi kimlik numaralı {ad}{vekilEki}";
        }

        private static string DvOraniYuzde(Dosya dosya) => (dosya.DamgaVergisiOrani / 10m).ToString("0.00", TrTR);

        private static string AcilisCumlesiDogrudan(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar)
        {
            var (borcluNo, borcluNoTuru) = BorcluNo(dosya);
            var satisBedeli = satis?.SatisBedeli ?? 0m;
            var satisTarihi = (satis?.SatisTarihi ?? dosya.KayitTarihi).ToString("dd.MM.yyyy", TrTR);
            return $"Dairenizin {borcluNo} {borcluNoTuru} numarasında kayıtlı mükellefi {dosya.AdiSoyadiUnvani}'ya ait {dosya.Plaka} plakalı {dosya.ModelYili} model {dosya.AracMarkasi} marka araç {satisTarihi} tarihinde {AliciBilgisi(satis)}'ye {satisBedeli.ToString("N2", TrTR)} TL + (%{dosya.KdvOrani.ToString("0.00", TrTR)}) {kdvTutari.ToString("N2", TrTR)} TL KDV + (%{DvOraniYuzde(dosya)}) {dvTutari.ToString("N2", TrTR)} TL Damga Vergisi olmak üzere toplam {toplamTutar.ToString("N2", TrTR)} TL ({SayiYaziCevirici.TutarYaziyla(toplamTutar)}) bedelle satılmıştır.";
        }

        private static string AcilisCumlesiUstYazi(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar)
        {
            var (borcluNo, _) = BorcluNo(dosya);
            var satisBedeli = satis?.SatisBedeli ?? 0m;
            var satisTarihi = (satis?.SatisTarihi ?? dosya.KayitTarihi).ToString("dd.MM.yyyy", TrTR);
            return $"{dosya.VergiDairesiAdi}'nün {borcluNo} vergi kimlik numarasında kayıtlı {dosya.AdiSoyadiUnvani}'a ait {dosya.Plaka} plakalı {dosya.ModelYili} model {dosya.AracMarkasi} marka araç {satisTarihi} tarihinde {AliciBilgisi(satis)}'ya {satisBedeli.ToString("N2", TrTR)} TL + (%{dosya.KdvOrani.ToString("0.00", TrTR)}) {kdvTutari.ToString("N2", TrTR)} TL KDV + (%{DvOraniYuzde(dosya)}) {dvTutari.ToString("N2", TrTR)} TL Damga Vergisi olmak üzere toplam {toplamTutar.ToString("N2", TrTR)} TL ({SayiYaziCevirici.TutarYaziyla(toplamTutar)}) bedelle satılmıştır.";
        }

        private static List<Paragraph> GovdeParagraflari(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal otoparkTutari, DateTime tahsilTarihi)
        {
            var satisBedeli = satis?.SatisBedeli ?? 0m;
            var teminat = dosya.Teminat;
            var kalanSonTutar = teminat > 0 ? satisBedeli - teminat : satisBedeli;
            var cekiciBedeli = satis?.CekiciBedeli ?? 0m;

            // "söz konusu araç için teminat olarak yatırılan ... tutarın mahsubundan sonra
            // kalan tutar" tüm öbeği (teminat mahsubu cümlesi) ve son tahsil tarihi idarenin
            // standart yazı örneğinde kalın yazılıyor - bkz. ParKarisik.
            var tahsilTarihiMetni = tahsilTarihi.ToString("dd.MM.yyyy", TrTR);
            Paragraph teminatParagrafi = teminat > 0
                ? ParKarisik(new (string, bool)[]
                {
                    ($"Araç satış bedeli olan {satisBedeli.ToString("N2", TrTR)} TL'den ", false),
                    ($"söz konusu araç için teminat olarak yatırılan {teminat.ToString("N2", TrTR)} TL tutarın mahsubundan sonra kalan tutar", true),
                    ($" {kalanSonTutar.ToString("N2", TrTR)} TL ile birlikte {kdvTutari.ToString("N2", TrTR)} TL KDV ve {dvTutari.ToString("N2", TrTR)} TL Damga Vergisinin ", false),
                    (tahsilTarihiMetni, true),
                    (" tarihi mesai bitimine kadar tahsil edilerek;", false)
                }, ilkSatirGirinti: 567)
                : ParKarisik(new (string, bool)[]
                {
                    ($"Araç satış bedeli olan {satisBedeli.ToString("N2", TrTR)} TL tutar ile birlikte {kdvTutari.ToString("N2", TrTR)} TL KDV ve {dvTutari.ToString("N2", TrTR)} TL Damga Vergisinin ", false),
                    (tahsilTarihiMetni, true),
                    (" tarihi mesai bitimine kadar tahsil edilerek;", false)
                }, ilkSatirGirinti: 567);

            return new List<Paragraph>
            {
                Bos(),
                teminatParagrafi,
                Bos(),
                ParKarisik(new (string, bool)[]
                {
                    ($"- Satış bedelinden öncelikle aracın otopark ücreti {otoparkTutari.ToString("N2", TrTR)} TL ve {cekiciBedeli.ToString("N2", TrTR)} TL çekici ücretinin ilgili otoparktan faturası alınmak suretiyle ödemesinin yapılması", true),
                    (",", false)
                }),
                ParKarisik(new (string, bool)[]
                {
                    ("- Aracın motorlu taşıtlar vergisi borçlarının mahsubunun yapılmasına müteakip", true),
                    (",", false)
                }),
                ParKarisik(new (string, bool, bool)[]
                {
                    ("- Aracın alıcısı adına tescili için ", false, false),
                    ("ilgili noterliğe", true, true),
                    (" gerekli yazışmaların yapılması,", false, false)
                }),
                ParKarisik(new (string, bool, bool)[]
                {
                    ("- Aracın bulunduğu otoparktan çıkarılması için ", false, false),
                    ("ilgili otoparka", true, true),
                    (" yazı yazılması,", false, false)
                }),
                ParKarisik(new (string, bool)[]
                {
                    ("- Aracın otoparkta kaldığı süre ile ilgili olarak ", false),
                    ("TÜVTÜRK", true),
                    ("'e gerekli yazışmaların yapılması ve yazıların birer suretinin alıcıya verilmesi gerekmektedir.", false)
                }),
                Bos(),
                Par("Gereğinin yapılarak sonucundan Müdürlüğümüze bilgi verilmesini arz ederim.", ilkSatirGirinti: 567)
            };
        }

        private static byte[] BelgeOlustur(List<Paragraph> acilisParagraflari, List<Paragraph> govdeParagraflari)
        {
            using var ms = new MemoryStream();
            using (var belge = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
            {
                var anaBolum = belge.AddMainDocumentPart();
                anaBolum.Document = new Document();
                var govde = anaBolum.Document.AppendChild(new Body());

                foreach (var p in acilisParagraflari) govde.AppendChild(p);
                foreach (var p in govdeParagraflari) govde.AppendChild(p);

                govde.AppendChild(new SectionProperties(
                    new PageSize { Width = 11906, Height = 16838 },
                    new PageMargin { Top = 1417, Bottom = 1417, Left = 1417, Right = 1134, Header = 708, Footer = 708 }));

                anaBolum.Document.Save();
            }
            return ms.ToArray();
        }

        private static Paragraph Bos() => Par(string.Empty);

        private static Paragraph Par(string metin, JustificationValues? hiza = null, bool kalin = false, int? ilkSatirGirinti = null)
            => ParKarisik(new[] { (metin, kalin) }, hiza, ilkSatirGirinti);

        // Aynı paragraf içinde bazı kelimelerin (ör. "tutar", "ve") kalın, geri kalanının
        // normal yazılması gerektiğinde kullanılır - vergi dairesine yazılan resmi yazılarda
        // idarenin standart olarak kalın yazdığı yerleri birebir yansıtmak için (bkz.
        // GovdeParagraflari teminat cümlesi).
        private static Paragraph ParKarisik(IEnumerable<(string Metin, bool Kalin)> parcalar, JustificationValues? hiza = null, int? ilkSatirGirinti = null)
            => ParKarisik(parcalar.Select(p => (p.Metin, p.Kalin, false)), hiza, ilkSatirGirinti);

        // Bazı kelimelerin (ör. "ilgili noterliğe", "ilgili otoparka") kalın VE altı çizili
        // olması gerektiğinde kullanılır - bkz. GovdeParagraflari bülten listesi.
        private static Paragraph ParKarisik(IEnumerable<(string Metin, bool Kalin, bool AltiCizili)> parcalar, JustificationValues? hiza = null, int? ilkSatirGirinti = null)
        {
            var pPr = new ParagraphProperties(
                new Justification { Val = hiza ?? JustificationValues.Both },
                new SpacingBetweenLines { After = "160", Line = "300", LineRule = LineSpacingRuleValues.Auto });
            if (ilkSatirGirinti.HasValue)
            {
                pPr.Append(new Indentation { FirstLine = ilkSatirGirinti.Value.ToString() });
            }

            var paragraf = new Paragraph(pPr);
            foreach (var (metin, kalin, altiCizili) in parcalar)
            {
                var rPr = new RunProperties(new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman" }, new FontSize { Val = "24" });
                if (kalin) rPr.Append(new Bold());
                if (altiCizili) rPr.Append(new Underline { Val = UnderlineValues.Single });
                paragraf.Append(new Run(rPr, new Text(metin) { Space = SpaceProcessingModeValues.Preserve }));
            }
            return paragraf;
        }
    }
}
