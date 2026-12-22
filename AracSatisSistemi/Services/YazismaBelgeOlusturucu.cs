using System.Globalization;
using System.Linq;
using AracSatisSistemi.Models;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace AracSatisSistemi.Services
{
    // Bir paragrafın içindeki normal/kalın/altı çizili bir metin parçası.
    public readonly record struct BelgeParcasi(string Metin, bool Kalin = false, bool AltiCizili = false);

    // Bir paragrafın tamamı: metin parçaları + idarenin standart yazı biçimindeki ilk satır
    // girintisinin bu paragrafa uygulanıp uygulanmayacağı (bkz. orijinal Word kodundaki
    // "ilkSatirGirinti: 567" çağrıları - belgeden belgeye, hatta aynı belgede paragraftan
    // paragrafa değişebiliyor, bu yüzden her paragrafta AYRI AYRI belirtiliyor).
    public readonly record struct BelgeParagrafi(BelgeParcasi[] Parcalar, bool IlkSatirGirintili = false)
    {
        public static BelgeParagrafi Tek(string metin, bool ilkSatirGirintili = false) =>
            new(new[] { new BelgeParcasi(metin) }, ilkSatirGirintili);
    }

    // Yazışma ekranındaki belge üretim butonları için Word (.docx) çıktısı oluşturur:
    // 1) "İç Yazışma", 2) "Üst Yazı" (artık kullanılmıyor ama korunuyor), 3) KEYS Şablon 2
    // (6183/86 Tarih Talep), 4) KEYS Şablon 3 (Alıcıya Terk/Fark Bildirimi). "İçerik"
    // metotları (IcYazismaIcerik vb.) belgenin GERÇEK metnini üretir - hem Word çıktısı hem
    // de Yazışma ekranındaki "PDF Olarak Kaydet" önizlemesi AYNI bu içerikten beslenir,
    // böylece iki çıktı asla birbirinden farklılaşmaz (bkz. YazismaController,
    // Views/Yazisma/Index.cshtml).
    public static class YazismaBelgeOlusturucu
    {
        private static readonly CultureInfo TrTR = new("tr-TR");
        private static readonly BelgeParagrafi Bos = BelgeParagrafi.Tek(string.Empty);

        public static List<BelgeParagrafi> IcYazismaIcerik(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar, decimal otoparkTutari, DateTime tahsilTarihi)
        {
            var icerik = new List<BelgeParagrafi> { BelgeParagrafi.Tek(AcilisCumlesiDogrudan(dosya, satis, kdvTutari, dvTutari, toplamTutar), ilkSatirGirintili: true) };
            icerik.AddRange(GovdeIcerik(dosya, satis, kdvTutari, dvTutari, otoparkTutari, tahsilTarihi));
            return icerik;
        }

        public static byte[] VergiDairesiYazisiOlustur(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar, decimal otoparkTutari, DateTime tahsilTarihi)
            // Not: Belgede başlık (hitap/adres bloğu) ve "İlgi" satırı kasıtlı olarak yok -
            // yalnızca açılış cümlesi ve gövde metni kullanılır.
            => BelgeOlustur(IcYazismaIcerik(dosya, satis, kdvTutari, dvTutari, toplamTutar, otoparkTutari, tahsilTarihi));

        public static List<BelgeParagrafi> UstYaziIcerik(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar, decimal otoparkTutari, DateTime tahsilTarihi)
        {
            var icerik = new List<BelgeParagrafi> { BelgeParagrafi.Tek(AcilisCumlesiUstYazi(dosya, satis, kdvTutari, dvTutari, toplamTutar), ilkSatirGirintili: true) };
            icerik.AddRange(GovdeIcerik(dosya, satis, kdvTutari, dvTutari, otoparkTutari, tahsilTarihi));
            return icerik;
        }

        public static byte[] UstYaziOlustur(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal toplamTutar, decimal otoparkTutari, DateTime tahsilTarihi)
            // Not: Belgede başlık (T.C./Gelir İdaresi Başkanlığı/hitap bloğu), "Sayı"/"Konu"
            // ve "İlgi" satırları kasıtlı olarak yok - yalnızca açılış cümlesi ve gövde metni
            // kullanılır.
            => BelgeOlustur(UstYaziIcerik(dosya, satis, kdvTutari, dvTutari, toplamTutar, otoparkTutari, tahsilTarihi));

        // KEYS Şablon 2: 6183/86 Tek Satış Tarih Talep Yazısı. 1. ve/veya 2. Satış'ta (ya da
        // Pazarlık'ta) kazanılıp tamamlanmayan veya hiç alıcı çıkmayan bir ihale sonrası, araç
        // için vergi dairesinden 6183 sayılı Kanun Md. 86 uyarınca yeni bir (tek) satış tarihi
        // talep edilirken kullanılır (bkz. Dosya.Madde6183_86TalepIcinIlgiliSatis).
        public static List<BelgeParagrafi> Madde6183TekSatisTarihTalepIcerik(Dosya dosya, Satis ilgiliSatis, IReadOnlyList<DateTime> yillikIhaleTarihleri)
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

            return new List<BelgeParagrafi>
            {
                BelgeParagrafi.Tek(acilis, ilkSatirGirintili: true),
                Bos,
                BelgeParagrafi.Tek($"Söz konusu aracın 6183/86 Tek Satış'ının yapılabilmesi için {takvimCumlesi} gerekmektedir.", ilkSatirGirintili: true),
                Bos,
                BelgeParagrafi.Tek("Gereğinin yapılarak sonucundan Müdürlüğümüze bilgi verilmesini arz ederim.", ilkSatirGirintili: true)
            };
        }

        public static byte[] Madde6183TekSatisTarihTalepYazisiOlustur(Dosya dosya, Satis ilgiliSatis, IReadOnlyList<DateTime> yillikIhaleTarihleri)
            => BelgeOlustur(Madde6183TekSatisTarihTalepIcerik(dosya, ilgiliSatis, yillikIhaleTarihleri));

        // KEYS Şablon 3: Alıcıya Terk ve İhale Farkı Bildirim Yazısı. "Alıcıya Terk" işlemi
        // kaydedildiğinde ve/veya iki ihale arası (negatif) fark oluştuğunda, ilgili vergi
        // dairesine durumun ve tahsil edilmesi gereken tutarların bildirilmesi için kullanılır.
        public static List<BelgeParagrafi> AliciyaTerkVeFarkBildirimIcerik(Dosya dosya, IptalIade? iptalIade, (string KimdenTahsilEdilecek, decimal FarkTutari)? ihaleFarki)
        {
            var (borcluNo, borcluNoTuru) = BorcluNo(dosya);
            var icerik = new List<BelgeParagrafi>();

            var acilis = $"Dairenizin {borcluNo} {borcluNoTuru} numarasında kayıtlı mükellefi {dosya.AdiSoyadiUnvani}'ya ait {dosya.Plaka} plakalı {dosya.ModelYili} model {dosya.AracMarkasi} marka araca ilişkin aşağıdaki hususların bilgilerinize arz olunur.";
            icerik.Add(BelgeParagrafi.Tek(acilis, ilkSatirGirintili: true));
            icerik.Add(Bos);

            if (iptalIade != null && iptalIade.AliciyaTerkSecildi)
            {
                var terkAdi = iptalIade.TerkEdilenAdiSoyadi ?? "……………";
                var terkKimlik = iptalIade.TerkEdilenKimlikNo ?? "……………";
                var terkTutari = (iptalIade.TerkTutari ?? 0m).ToString("N2", TrTR);
                var terkTarihi = (iptalIade.TerkTarihi ?? DateTime.Today).ToString("dd.MM.yyyy", TrTR);
                icerik.Add(BelgeParagrafi.Tek($"- Söz konusu araç, {iptalIade.TerkEdilenSatisTuru ?? "ihale"}yi kazanıp süresinde işlemlerini tamamlamayan {terkKimlik} vergi/T.C. kimlik numaralı {terkAdi}'ya, 6183 sayılı Kanunun 86. maddesi uyarınca {terkTarihi} tarihinde {terkTutari} TL bedel üzerinden resen (cebren) terk edilmiştir.", ilkSatirGirintili: true));
            }

            if (ihaleFarki.HasValue)
            {
                var farkTutari = ihaleFarki.Value.FarkTutari.ToString("N2", TrTR);
                icerik.Add(BelgeParagrafi.Tek($"- İlk ihale bedeli ile sonraki ihalede oluşan (daha düşük) bedel arasındaki {farkTutari} TL tutarındaki fark, 6183 sayılı Kanunun 86. maddesi uyarınca {ihaleFarki.Value.KimdenTahsilEdilecek}'dan tahsil edilmek üzere bildirilmiştir.", ilkSatirGirintili: true));
            }

            icerik.Add(Bos);
            icerik.Add(BelgeParagrafi.Tek("Gereğinin yapılarak sonucundan Müdürlüğümüze bilgi verilmesini arz ederim.", ilkSatirGirintili: true));
            return icerik;
        }

        public static byte[] AliciyaTerkVeFarkBildirimYazisiOlustur(Dosya dosya, IptalIade? iptalIade, (string KimdenTahsilEdilecek, decimal FarkTutari)? ihaleFarki)
            => BelgeOlustur(AliciyaTerkVeFarkBildirimIcerik(dosya, iptalIade, ihaleFarki));

        // Tek Satış Yazısı: 1. ve 2. Satış'ın (biri "hiç alıcı çıkmadı", diğeri "kazanılıp
        // ödenmedi" olabilir - her iki açık artırmanın da kendi gerçek sonucu ayrı ayrı
        // anlatılır) sonrasında, araç için 6183 sayılı Kanun Md. 85/86 uyarınca TEK SATIŞ
        // talep edilirken kullanılır - idarenin gerçek yazı örneğiyle birebir aynı dille.
        // Yalnızca Dosya.Asama == Madde6183_86Bekliyor iken uygundur (bu durumda 1. ve 2.
        // Satış kayıtlarının ikisi de her zaman mevcuttur - bkz. Dosya.Asama).
        public static List<BelgeParagrafi> TekSatisTalepIcerik(Dosya dosya, Satis birinciSatis, Satis ikinciSatis)
        {
            var (borcluNo, borcluNoTuru) = BorcluNo(dosya);
            var acilis = $"Dairenizin {borcluNo} {borcluNoTuru} numarasında kayıtlı mükellefi {dosya.AdiSoyadiUnvani}'den haczedilerek ilgi sayılı yazınıza istinaden satışa çıkarılan {dosya.Plaka} plakalı araç {AcikArtirmaCumlesi(birinciSatis, "1 inci")} {AcikArtirmaCumlesi(ikinciSatis, "2 nci")}";

            return new List<BelgeParagrafi>
            {
                BelgeParagrafi.Tek(acilis, ilkSatirGirintili: true),
                Bos,
                BelgeParagrafi.Tek("Bu nedenle 6183 sayılı Amme Alacaklarının Tahsil Usulü Hakkında Kanunun 86 ncı maddesi gereğince işlem yapılabilmesi için dairenizce 85 inci ve müteakip maddeleri gereğince yeniden ilana alınarak, tek satışa çıkarılması gerekmektedir.", ilkSatirGirintili: true),
                Bos,
                BelgeParagrafi.Tek("Bilgi edinilmesi ve gereğini arz ederim.", ilkSatirGirintili: true)
            };
        }

        public static byte[] TekSatisTalepYazisiOlustur(Dosya dosya, Satis birinciSatis, Satis ikinciSatis)
            => BelgeOlustur(TekSatisTalepIcerik(dosya, birinciSatis, ikinciSatis));

        // Alıcıya Terk + Tek Satış Yazısı: 1. ve 2. Satış'ın ardından araç 6183/86 uyarınca
        // tek satışa çıkarılmış, o da (alıcı hiç çıkmayarak ya da yine kazanılıp ödenmeyerek)
        // sonuçsuz kalmıştır - idarenin gerçek yazı örneğiyle birebir aynı dille, tahsil
        // edilecek tutar + alıcıya terk talebini tek seferde bildirir. Yalnızca Dosya.Asama
        // == AliciyaTerkBekliyor VE süreç 6183/86 Tek Satış üzerinden gelmişse uygundur.
        // "terkEdilenSatis" (bkz. Dosya.TerkEdilecekSatis) tek satışın kendisi alıcı
        // bulamadıysa 2. Satış'ı kazanıp ödemeyen GERÇEK alıcıyı, tek satışın kendi alıcısı
        // da kazanıp ödemediyse o alıcıyı gösterir.
        public static List<BelgeParagrafi> AliciyaTerkTekSatisIcerik(Dosya dosya, Satis birinciSatis, Satis ikinciSatis, Satis tekSatis, Satis terkEdilenSatis)
        {
            var (borcluNo, borcluNoTuru) = BorcluNo(dosya);
            var acilis = $"Dairenizin {borcluNo} {borcluNoTuru} numarasında kayıtlı mükellefi {dosya.AdiSoyadiUnvani}'ye ait {dosya.Plaka} plakalı araç {AcikArtirmaCumlesi(birinciSatis, "1 inci")} {AcikArtirmaCumlesi(ikinciSatis, "2 nci")}";

            var tekSatisTarihi = tekSatis.SatisTarihi.ToString("dd.MM.yyyy", TrTR);
            var tekSatisSonucu = tekSatis.SatisSonucu == SatisSonucu.AliciIslemYapmadi
                ? $"{AliciBilgisiDogru(tekSatis)}'e {(tekSatis.SatisBedeli ?? 0m).ToString("N2", TrTR)} TL bedelle satılmış ancak adı geçen, araç bedelini ödememiştir"
                : "alıcı çıkmamıştır";
            var tekSatisParagrafi = $"Araç 6183 sayılı Kanunun 86 ncı maddesi gereğince {tekSatisTarihi} tarihinde tek satış olarak ihaleye çıkarılmış olup {tekSatisSonucu}.";

            var terkTutari = (terkEdilenSatis.SatisBedeli ?? 0m).ToString("N2", TrTR);
            var kdvTutari = Math.Round((terkEdilenSatis.SatisBedeli ?? 0m) * dosya.KdvOrani / 100m, 2).ToString("N2", TrTR);
            var dvTutari = Math.Round((terkEdilenSatis.SatisBedeli ?? 0m) * dosya.DamgaVergisiOrani / 1000m, 2).ToString("N2", TrTR);
            var sonucParagrafi = $"Bu itibarla, {AliciBilgisiDogru(terkEdilenSatis)}'den ödenmesi gereken {terkTutari} TL'nin ve (%{dosya.KdvOrani.ToString("0.00", TrTR)}) {kdvTutari} TL KDV ile (%{DvOraniYuzde(dosya)}) {dvTutari} TL Damga Vergisinin 6183 sayılı Kanunun 86 ncı maddesi gereğince hesaplanması gereken tecil faizi ile birlikte tahsili, tahsil edilen tutardan öncelikle otopark ücreti ve Motorlu Taşıtlar Vergisinin, kalan tutar bulunması halinde ise bu tutarın mükellefin dairenize olan borçlarına mahsubu yapılarak aracın alıcıya terk edilmesi gerekmektedir.";

            return new List<BelgeParagrafi>
            {
                BelgeParagrafi.Tek(acilis, ilkSatirGirintili: true),
                Bos,
                BelgeParagrafi.Tek(tekSatisParagrafi, ilkSatirGirintili: true),
                Bos,
                BelgeParagrafi.Tek(sonucParagrafi, ilkSatirGirintili: true),
                Bos,
                BelgeParagrafi.Tek("Bilgi edinilmesi ve gereğini arz ederim.", ilkSatirGirintili: true)
            };
        }

        public static byte[] AliciyaTerkTekSatisYazisiOlustur(Dosya dosya, Satis birinciSatis, Satis ikinciSatis, Satis tekSatis, Satis terkEdilenSatis)
            => BelgeOlustur(AliciyaTerkTekSatisIcerik(dosya, birinciSatis, ikinciSatis, tekSatis, terkEdilenSatis));

        // "1 inci"/"2 nci" açık artırmanın GERÇEK sonucuna göre: hiç alıcı çıkmadıysa
        // "satılamamış olup,", kazanılıp ödenmediyse "... bedelle satılmış ancak adı geçen,
        // araç bedelini ödememiştir." (bu durumda cümle/paragraf burada sona erer).
        private static string AcikArtirmaCumlesi(Satis satis, string siraAdi)
        {
            var tarih = satis.SatisTarihi.ToString("dd.MM.yyyy", TrTR);
            if (satis.SatisSonucu == SatisSonucu.AliciIslemYapmadi)
            {
                return $"{tarih} tarihinde saat 10.00'da yapılan {siraAdi} açık artırmada {AliciBilgisiDogru(satis)}'e {(satis.SatisBedeli ?? 0m).ToString("N2", TrTR)} TL bedelle satılmış ancak adı geçen, araç bedelini ödememiştir.";
            }
            return $"{tarih} tarihinde saat 10.00'da yapılan {siraAdi} açık artırmada satılamamış olup,";
        }

        // AliciBilgisi'nden farklı olarak alıcının gerçek kimlik türünü (T.C. kimlik / vergi
        // kimlik) doğru gösterir - idarenin gerçek yazı örneklerinde bu ayrım net yapılıyor.
        private static string AliciBilgisiDogru(Satis? satis)
        {
            var ad = satis?.AliciAdiSoyadi ?? "……………";
            var vekilEki = !string.IsNullOrWhiteSpace(satis?.AliciVekili) ? $" (Vekili {satis!.AliciVekili})" : "";
            if (!string.IsNullOrWhiteSpace(satis?.AliciTCKN)) return $"{satis.AliciTCKN} T.C. kimlik numaralı {ad}{vekilEki}";
            if (!string.IsNullOrWhiteSpace(satis?.AliciVKN)) return $"{satis.AliciVKN} vergi kimlik numaralı {ad}{vekilEki}";
            return $"…………… T.C. kimlik numaralı {ad}{vekilEki}";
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

        private static List<BelgeParagrafi> GovdeIcerik(Dosya dosya, Satis? satis, decimal kdvTutari, decimal dvTutari, decimal otoparkTutari, DateTime tahsilTarihi)
        {
            var satisBedeli = satis?.SatisBedeli ?? 0m;
            var teminat = dosya.Teminat;
            var kalanSonTutar = teminat > 0 ? satisBedeli - teminat : satisBedeli;

            // "söz konusu araç için teminat olarak yatırılan ... tutarın mahsubundan sonra
            // kalan tutar" tüm öbeği (teminat mahsubu cümlesi) ve son tahsil tarihi idarenin
            // standart yazı örneğinde kalın yazılıyor; bu paragraf (açılış cümlesi gibi) ilk
            // satır girintili - ama sonraki madde paragrafları ve kapanış cümlesi DEĞİL.
            var tahsilTarihiMetni = tahsilTarihi.ToString("dd.MM.yyyy", TrTR);
            BelgeParcasi[] teminatParcalari = teminat > 0
                ? new[]
                {
                    new BelgeParcasi($"Araç satış bedeli olan {satisBedeli.ToString("N2", TrTR)} TL'den "),
                    new BelgeParcasi($"söz konusu araç için teminat olarak yatırılan {teminat.ToString("N2", TrTR)} TL tutarın mahsubundan sonra kalan tutar", Kalin: true),
                    new BelgeParcasi($" {kalanSonTutar.ToString("N2", TrTR)} TL ile birlikte {kdvTutari.ToString("N2", TrTR)} TL KDV ve {dvTutari.ToString("N2", TrTR)} TL Damga Vergisinin "),
                    new BelgeParcasi(tahsilTarihiMetni, Kalin: true),
                    new BelgeParcasi(" tarihi mesai bitimine kadar tahsil edilerek;")
                }
                : new[]
                {
                    new BelgeParcasi($"Araç satış bedeli olan {satisBedeli.ToString("N2", TrTR)} TL tutar ile birlikte {kdvTutari.ToString("N2", TrTR)} TL KDV ve {dvTutari.ToString("N2", TrTR)} TL Damga Vergisinin "),
                    new BelgeParcasi(tahsilTarihiMetni, Kalin: true),
                    new BelgeParcasi(" tarihi mesai bitimine kadar tahsil edilerek;")
                };

            return new List<BelgeParagrafi>
            {
                Bos,
                new BelgeParagrafi(teminatParcalari, IlkSatirGirintili: true),
                Bos,
                new BelgeParagrafi(new[]
                {
                    new BelgeParcasi($"- Satış bedelinden öncelikle aracın otopark ücreti {otoparkTutari.ToString("N2", TrTR)} TL tutarının ilgili otoparktan faturası alınmak suretiyle ödemesinin yapılması", Kalin: true),
                    new BelgeParcasi(",")
                }),
                new BelgeParagrafi(new[]
                {
                    new BelgeParcasi("- Aracın motorlu taşıtlar vergisi borçlarının mahsubunun yapılmasına müteakip", Kalin: true),
                    new BelgeParcasi(",")
                }),
                new BelgeParagrafi(new[]
                {
                    new BelgeParcasi("- Aracın alıcısı adına tescili için "),
                    new BelgeParcasi("ilgili noterliğe", Kalin: true, AltiCizili: true),
                    new BelgeParcasi(" gerekli yazışmaların yapılması,")
                }),
                new BelgeParagrafi(new[]
                {
                    new BelgeParcasi("- Aracın bulunduğu otoparktan çıkarılması için "),
                    new BelgeParcasi("ilgili otoparka", Kalin: true, AltiCizili: true),
                    new BelgeParcasi(" yazı yazılması,")
                }),
                new BelgeParagrafi(new[]
                {
                    new BelgeParcasi("- Aracın otoparkta kaldığı süre ile ilgili olarak "),
                    new BelgeParcasi("TÜVTÜRK", Kalin: true),
                    new BelgeParcasi("'e gerekli yazışmaların yapılması ve yazıların birer suretinin alıcıya verilmesi gerekmektedir.")
                }),
                Bos,
                BelgeParagrafi.Tek("Gereğinin yapılarak sonucundan Müdürlüğümüze bilgi verilmesini arz ederim.")
            };
        }

        private static byte[] BelgeOlustur(List<BelgeParagrafi> icerik)
        {
            using var ms = new MemoryStream();
            using (var belge = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
            {
                var anaBolum = belge.AddMainDocumentPart();
                anaBolum.Document = new Document();
                var govde = anaBolum.Document.AppendChild(new Body());

                foreach (var paragraf in icerik)
                {
                    govde.AppendChild(ParagrafOlustur(paragraf.Parcalar, ilkSatirGirinti: paragraf.IlkSatirGirintili ? 567 : (int?)null));
                }

                govde.AppendChild(new SectionProperties(
                    new PageSize { Width = 11906, Height = 16838 },
                    new PageMargin { Top = 1417, Bottom = 1417, Left = 1417, Right = 1134, Header = 708, Footer = 708 }));

                anaBolum.Document.Save();
            }
            return ms.ToArray();
        }

        private static Paragraph ParagrafOlustur(BelgeParcasi[] parcalar, JustificationValues? hiza = null, int? ilkSatirGirinti = null)
        {
            var pPr = new ParagraphProperties(
                new Justification { Val = hiza ?? JustificationValues.Both },
                new SpacingBetweenLines { After = "160", Line = "300", LineRule = LineSpacingRuleValues.Auto });
            if (ilkSatirGirinti.HasValue)
            {
                pPr.Append(new Indentation { FirstLine = ilkSatirGirinti.Value.ToString() });
            }

            var paragraf = new Paragraph(pPr);
            foreach (var parca in parcalar)
            {
                var rPr = new RunProperties(new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman" }, new FontSize { Val = "24" });
                if (parca.Kalin) rPr.Append(new Bold());
                if (parca.AltiCizili) rPr.Append(new Underline { Val = UnderlineValues.Single });
                paragraf.Append(new Run(rPr, new Text(parca.Metin) { Space = SpaceProcessingModeValues.Preserve }));
            }
            return paragraf;
        }
    }
}
