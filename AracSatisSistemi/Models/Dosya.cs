using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AracSatisSistemi.Models
{
    // KAYIT İŞLEMLERİ ekranına karşılık gelen ana entity.
    public class Dosya
    {
        public int Id { get; set; }

        // Sistem tarafından otomatik üretilir (ör: 2026/000123)
        [Display(Name = "Dosya No")]
        public string DosyaNo { get; set; } = string.Empty;

        public DateTime KayitTarihi { get; set; } = DateTime.Now;

        // ---- İLGİLİ VERGİ DAİRESİ ----
        [Required, Display(Name = "Vergi Dairesi Adı")]
        public string VergiDairesiAdi { get; set; } = string.Empty;

        [Display(Name = "Vergi Dairesi Yazı Tarihi")]
        [DataType(DataType.Date)]
        public DateTime? VergiDairesiYaziTarihi { get; set; }

        [Display(Name = "Vergi Dairesi Yazı Sayısı")]
        public string? VergiDairesiYaziSayisi { get; set; }

        [Display(Name = "Alacaklı Vergi Dairesi")]
        public string AlacakliVergiDairesi { get; set; } = string.Empty;

        // ---- BORÇLU MÜKELLEF BİLGİLERİ ----
        [Display(Name = "Vergi Kimlik Numarası")]
        [StringLength(10, MinimumLength = 10, ErrorMessage = "Vergi Kimlik Numarası 10 haneli olmalıdır.")]
        [GecerliVKN]
        public string? VergiKimlikNumarasi { get; set; }

        [Display(Name = "T.C. Kimlik Numarası")]
        [StringLength(11, MinimumLength = 11, ErrorMessage = "T.C. Kimlik Numarası 11 haneli olmalıdır.")]
        [GecerliTCKN]
        public string? TCKimlikNumarasi { get; set; }

        [Required, Display(Name = "Adı Soyadı / Unvanı")]
        public string AdiSoyadiUnvani { get; set; } = string.Empty;

        [Display(Name = "Kanuni Temsilci / Ortak vb.")]
        public string? KanuniTemsilci { get; set; }

        // ---- ARAÇ BİLGİ GİRİŞİ ----
        // Geçerli bir Türkiye plaka formatı: 2 haneli il kodu (01-81) + 1-3 harf (Q, W, X
        // kullanılmaz) + 2-4 haneli rakam, harf/rakam sayısı herhangi bir kombinasyonda
        // olabilir (ör. 34A1234, 34AB12, 34AB123, 34AB1234, 34ABC12, 34ABC123).
        [Required, Display(Name = "Plaka")]
        [RegularExpression(@"^(0[1-9]|[1-7][0-9]|8[01])[A-PR-VYZ]{1,3}\d{2,4}$",
            ErrorMessage = "Geçerli bir plaka giriniz (ör. 34ABC123; il kodu 01-81 olmalı, Q/W/X harfleri kullanılmaz).")]
        public string Plaka { get; set; } = string.Empty;

        [Required, Display(Name = "Cinsi")]
        public string AracCinsi { get; set; } = string.Empty;

        [Required, Display(Name = "Markası")]
        public string AracMarkasi { get; set; } = string.Empty;

        [Display(Name = "Tipi")]
        public string? AracTipi { get; set; }

        [Display(Name = "Model Yılı")]
        public int ModelYili { get; set; }

        [Display(Name = "Renk")]
        public string? Renk { get; set; }

        [Display(Name = "Ruhsat Var mı?")]
        public bool RuhsatVar { get; set; }

        [Display(Name = "Anahtar Var mı?")]
        public bool AnahtarVar { get; set; }

        [Display(Name = "Çekici Var mı?")]
        public bool CekiciVar { get; set; }

        [Display(Name = "Aracın Bulunduğu Otopark")]
        public string? OtoparkAdi { get; set; }

        // Otopark ücreti normalde Araç Cinsi'nin (AracCinsleri tablosundaki) sabit
        // kategorisine göre hesaplanır; bazı araçlar (ör. küçük bir kamyonet) o kategorinin
        // tipik örneklerinden küçük kalabildiğinden, memur bu dosyaya özel olarak daha düşük
        // bir kategoriden ücretlendirilmesine izin verebilsin diye elle bir kategori seçilebilir.
        // Boş bırakılırsa (varsayılan) Araç Cinsi'nin kendi kategorisi kullanılmaya devam eder.
        [Display(Name = "Otopark Ücret Kategorisi (elle seçim)")]
        public OtoparkAracKategorisi? OtoparkKategorisiOverride { get; set; }

        [Display(Name = "Hasar Durumu")]
        public string? HasarDurumu { get; set; }

        [Display(Name = "Muhammen Bedeli (TL)")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal MuhammenBedel { get; set; }

        // %1 - %10 - %20 seçenekleri
        [Display(Name = "KDV Oranı (%)")]
        public int KdvOrani { get; set; } = 1;

        [Display(Name = "Otoparka Giriş Tarihi")]
        [DataType(DataType.Date)]
        public DateTime? OtoparkaGirisTarihi { get; set; }

        // ---- KOMİSYON BİLGİLERİ (kayıt anındaki anlık görüntü - snapshot) ----
        [Display(Name = "Komisyon Başkanı")]
        public string? KomisyonBaskani { get; set; }
        [Display(Name = "Komisyon Üyesi 1")]
        public string? KomisyonUye1 { get; set; }
        [Display(Name = "Komisyon Üyesi 2")]
        public string? KomisyonUye2 { get; set; }
        [Display(Name = "Komisyon Üyesi 3")]
        public string? KomisyonUye3 { get; set; }

        public DosyaDurumu Durum { get; set; } = DosyaDurumu.Kayitli;

        // Durum = Silindi olduğunda bu dosyanın ne zaman silindiğini gösterir (bkz.
        // DosyaController.Sil); yalnızca Tüm Detay'da görünür.
        [Display(Name = "Silinme Tarihi")]
        public DateTime? SilinmeTarihi { get; set; }

        // ---- SATIŞ BİLGİLERİ (Kayıt anında otomatik hesaplanan planlanan ihale tarihleri) ----
        // İhaleler her hafta Çarşamba günü yapılır. 1. Satış = kayıttan sonraki ilk Çarşamba,
        // 2. Satış = 1. Satıştan bir sonraki Çarşamba. Resmi tatile denk gelirse bir hafta ertelenir.
        // Sonuç/bedel/alıcı bilgileri ihale gerçekleştikten sonra "Satışa İlişkin Bilgiler"
        // ekranından (Satis entity'si olarak) ayrıca girilir.
        [Display(Name = "1. Satış Tarihi")]
        [DataType(DataType.Date)]
        public DateTime Satis1Tarihi { get; set; }

        [Display(Name = "2. Satış Tarihi")]
        [DataType(DataType.Date)]
        public DateTime Satis2Tarihi { get; set; }

        // Navigasyon
        public List<Satis> Satislar { get; set; } = new();
        public IptalIade? IptalIade { get; set; }

        // ---- HESAPLANAN (VERİTABANINDA TUTULMAYAN) ALANLAR ----
        // Muhammen bedel 10.000 TL üzerindeyse %5 teminat hesaplanır.
        [NotMapped]
        [Display(Name = "Teminat (TL)")]
        public decimal Teminat => MuhammenBedel > 10000m ? Math.Round(MuhammenBedel * 0.05m, 2) : 0m;

        // Damga vergisi oranı (binde) - kayıt anında varsayılan güncel orana (5,69) göre
        // doldurulur ama dosya bazında düzenlenebilir; zamanla değişen resmi orana göre
        // eski dosyalarda geçmişteki oran, yeni dosyalarda güncel oran saklı kalabilsin diye.
        [Display(Name = "Damga Vergisi Oranı (Binde)")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal DamgaVergisiOrani { get; set; } = 5.69m;

        [NotMapped]
        [Display(Name = "Damga Vergisi Tutarı (TL)")]
        public decimal DamgaVergisiTutari => Math.Round(MuhammenBedel * DamgaVergisiOrani / 1000m, 2);

        // Satış sürecinin dört sabit aşaması + "Alıcıya Terk" (6183 sayılı Kanun Md. 85/86)
        // terminal sonucu. Hangi aşamanın bekleniyor olduğu Satislar geçmişinden (Asama
        // özelliği) hesaplanır; SatisController ve IptalIadeController bu tek kaynağı kullanır.
        public enum SurecAsamasi
        {
            BirinciSatisBekliyor,
            IkinciSatisBekliyor,
            PazarlikBekliyor,
            Madde6183_86Bekliyor,
            AliciyaTerkBekliyor,
            // Pazarlık'ta (hiç alıcı çıkmama senaryosunda) 6 ay 15 gün (195 gün) boyunca
            // sınırsız yeniden deneme yapılabilir; bu süre ilk pazarlık denemesinden itibaren
            // dolduğu hâlde hâlâ alıcı yoksa araç artık pazarlıkta tutulmaz, vergi dairesine
            // iade edilmek üzere bu aşamaya düşer (bkz. PazarlikIadeSonTarihi, IptalIadeController.VergiDairesineIade).
            VergiDairesineIadeBekliyor,
            // Hem Pazarlık hem (modellenmemiş bir yol yüzünden) başka aşama kalmadığında;
            // pratikte oluşması beklenmez ama güvenlik amaçlı bir "dur" durumu olarak tutulur.
            SurecTamamlandi
        }

        // Pazarlık'ta "Alıcı Çıkmadı" olarak girilmiş TÜM denemeler arasında en son girileni -
        // Asama ve PazarlikIadeSonTarihi hesaplarının üzerine kurulduğu tek kaynak.
        private Satis? SonKayit(SatisTuru tur) => Satislar.Where(s => s.SatisTuru == tur).OrderByDescending(s => s.Id).FirstOrDefault();

        // Aktif bir dosyanın süreçte tam olarak hangi aşamada olduğunu belirler. İki temel dal
        // vardır: (1) bir aşamada HİÇ alıcı çıkmazsa ("Alıcı Çıkmadı") bir sonraki PLANLI
        // aşamaya (1.Satış->2.Satış->Pazarlık) geçilir; (2) bir aşamayı kazanan alıcı işlemini
        // TAMAMLAMAZSA ("Alıcı İşlem Yapmadı") hemen ardından TEK BİR yeniden-satış denemesi
        // yapılır (2.Satış'ın kendisi ya da 6183/86 Tek Satış) - bu deneme de alıcı bulamazsa
        // (sonucu ne olursa olsun) süreç "Alıcıya Terk" ile sonuçlanır; Pazarlık'a hiç girilmez.
        // Satislar navigasyon koleksiyonunun yüklenmiş (Include) olması gerekir.
        [NotMapped]
        public SurecAsamasi Asama
        {
            get
            {
                var birinci = Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.BirinciSatis);
                if (birinci == null) return SurecAsamasi.BirinciSatisBekliyor;

                // 1. Satış'ta araç satıldıysa süreç orada biter - asla bir 2. Satış denemesi
                // yapılmaz (bkz. Durum=Satildi). Bu kontrol olmadan, ikinci==null tek başına
                // "2. Satış Bekliyor" sanılıp Sorgu gibi ekranlarda satılmış bir dosya için
                // yanlışlıkla bekleyen bir 2. Satış satırı gösterilebiliyordu.
                if (birinci.SatisSonucu == SatisSonucu.Satildi) return SurecAsamasi.SurecTamamlandi;

                var ikinci = Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.IkinciSatis);
                if (ikinci == null) return SurecAsamasi.IkinciSatisBekliyor;

                if (birinci.SatisSonucu == SatisSonucu.AliciIslemYapmadi)
                {
                    // 2. Satış, 1. Satışı kazanıp kaçan alıcı yüzünden yapılan yeniden-satış
                    // denemesidir: burada hiç alıcı çıkmazsa VEYA 2. Satış'ı kazanan alıcı da
                    // işlem yapmazsa doğrudan Alıcıya Terk'e gidilir - 6183/86 Tek Satış BURADA
                    // uygulanmaz (kullanıcı teyidi: 1. Satış zaten satıldığından, 6183/86'ya
                    // düşmenin ön koşulu olan "1. Satış'ta hiç alıcı çıkmaması" burada sağlanmaz;
                    // 6183/86 yalnızca aşağıdaki "1. Satış'ta hiç alıcı çıkmadı + 2. Satış'ı
                    // kazanan alıcı işlem yapmadı" dalında devreye girer).
                    if (ikinci.SatisSonucu == SatisSonucu.AliciCikmadi || ikinci.SatisSonucu == SatisSonucu.AliciIslemYapmadi)
                    {
                        return SurecAsamasi.AliciyaTerkBekliyor;
                    }

                    return SurecAsamasi.SurecTamamlandi; // ikinci == Satildi ise bu noktaya hiç gelinmez (Durum=Satildi olur)
                }

                if (ikinci.SatisSonucu == SatisSonucu.AliciCikmadi)
                {
                    // Her iki planlı ihalede de hiç alıcı çıkmadı - gerçek "satılamadı", Pazarlık'a girilir.
                    // Pazarlık'ta (1./2. Satış'ın aksine) birden fazla deneme yapılabildiğinden en
                    // SON girilen pazarlık denemesi esas alınır.
                    var pazarlik = SonKayit(SatisTuru.Pazarlik);
                    if (pazarlik == null) return SurecAsamasi.PazarlikBekliyor;

                    if (pazarlik.SatisSonucu == SatisSonucu.AliciIslemYapmadi)
                    {
                        // Pazarlıkta alıcı ÇIKIP işlemini tamamlamazsa, 1./2. Satış'ın aksine burada
                        // 6183/86 Tek Satış denenmez - doğrudan Alıcıya Terk'e düşer (6183 sayılı
                        // Kanun Md. 85/86) ve dosya pasife düşüp kapanır.
                        return SurecAsamasi.AliciyaTerkBekliyor;
                    }

                    if (pazarlik.SatisSonucu == SatisSonucu.AliciCikmadi)
                    {
                        // Pazarlıkta HİÇ alıcı çıkmazsa (6183/86 burada uygulanmaz): ilk pazarlık
                        // denemesinden itibaren 6 ay 15 gün boyunca sınırsız yeniden deneme
                        // yapılabilir; süre dolduğunda hâlâ alıcı yoksa araç vergi dairesine
                        // iade edilmek üzere bekler (bkz. PazarlikIadeSonTarihi).
                        var sonTarih = PazarlikIadeSonTarihi;
                        return sonTarih.HasValue && DateTime.Today > sonTarih.Value
                            ? SurecAsamasi.VergiDairesineIadeBekliyor
                            : SurecAsamasi.PazarlikBekliyor;
                    }

                    return SurecAsamasi.SurecTamamlandi; // pazarlik == Satildi ise bu noktaya hiç gelinmez (Durum=Satildi olur)
                }

                if (ikinci.SatisSonucu != SatisSonucu.AliciIslemYapmadi)
                {
                    // ikinci == Satildi ise bu noktaya hiç gelinmez (Durum=Satildi olur); yine de
                    // savunma amaçlı - yanlışlıkla "Bekliyor" etiketi üretmemek için burada durulur.
                    return SurecAsamasi.SurecTamamlandi;
                }

                // ikinci == AliciIslemYapmadi: 2. Satışı kazanıp kaçan alıcı yüzünden 6183/86
                // Tek Satış ile bir kez daha denenir; o da alıcı bulamazsa Alıcıya Terk olunur.
                var tekSatis = Satislar.FirstOrDefault(s => s.SatisTuru == SatisTuru.Madde6183_86);
                return tekSatis == null ? SurecAsamasi.Madde6183_86Bekliyor : SurecAsamasi.AliciyaTerkBekliyor;
            }
        }

        // "Alıcıya Terk" aşamasındayken, 6183 sayılı Kanun Md. 85/86 uyarınca formun dayandığı
        // satış denemesi: bir aşamayı KAZANIP işlemini tamamlamayan ("Alıcı İşlem Yapmadı")
        // GERÇEK alıcı - formda o alıcının bilgileri otomatik dolar. Bu alıcı, Terk'e giden son
        // aşamadan (ör. Tek Satış) değil, zincirdeki en son GERÇEK kazananın bulunduğu aşamadan
        // gelir: ör. 2. Satış'ı kazanıp ödeme yapmayan biri varsa ama Tek Satış'a da hiç kimse
        // katılmadıysa ("Alıcı Çıkmadı"), terk yine 2. Satış'ı kazanan kişiye yapılır - Tek
        // Satış'ın kendisinin alıcısı yoktur. Yalnızca hiçbir aşamada hiç gerçek bir alıcı
        // olmadıysa (tüm aşamalar "Alıcı Çıkmadı"), form hangi satış türünün son deneme
        // olduğunu göstermek için ona düşer; bu durumda alıcı alanları boş kalır ve memur
        // gerekirse elle doldurur.
        [NotMapped]
        public Satis? TerkEdilecekSatis => Asama == SurecAsamasi.AliciyaTerkBekliyor ? SonIlgiliSatisDenemesi() : null;

        // 6183/86 Tek Satış için vergi dairesinden yeni tarih talep edilirken (bkz.
        // YazismaController, KEYS Şablon 2), bu talebe sebep olan (bir önceki aşamayı
        // kazanıp işlemini tamamlamayan ya da hiç alıcı çıkmayan) satış denemesi.
        [NotMapped]
        public Satis? Madde6183_86TalepIcinIlgiliSatis => Asama == SurecAsamasi.Madde6183_86Bekliyor ? SonIlgiliSatisDenemesi() : null;

        // TerkEdilecekSatis ve Madde6183_86TalepIcinIlgiliSatis'in ortak mantığı: GERÇEK bir
        // alıcısı olan (bir aşamayı KAZANIP işlemini tamamlamayan - "Alıcı İşlem Yapmadı") en
        // son (öncelik sırasına göre) satış denemesini döner - "Alıcıya Terk" her zaman o
        // alıcının kimliğiyle ilgilidir, aşamanın kendisi "hiç alıcı çıkmadı" (Alıcı Çıkmadı)
        // ile sonuçlanmış olsa bile (ör. Tek Satış'a da kimse katılmadıysa, terk yine 2.
        // Satış'ı kazanıp ödemeyen kişiye yapılır - Tek Satış'ın kendisinin "alıcısı" yoktur).
        // Hiçbir aşamada GERÇEK bir alıcı hiç olmadıysa (yalnızca "Alıcı Çıkmadı" aşamaları
        // varsa), en azından hangi satış türünün son deneme olduğunu göstermek için en
        // üstteki (öncelik sırasına göre) "Alıcı Çıkmadı" kaydına düşülür.
        private Satis? SonIlgiliSatisDenemesi()
        {
            var siralama = new[] { SatisTuru.Madde6183_86, SatisTuru.Pazarlik, SatisTuru.IkinciSatis, SatisTuru.BirinciSatis };

            foreach (var tur in siralama)
            {
                // Pazarlık'ta birden fazla deneme olabileceğinden (bkz. SonKayit) en son
                // girilen kayıt esas alınır - ilk denemelerin hepsi "Alıcı Çıkmadı" olup asıl
                // belirleyici (ör. işlem yapmayan alıcı) en sonda girilmiş olabilir.
                var kayit = SonKayit(tur);
                if (kayit != null && kayit.SatisSonucu == SatisSonucu.AliciIslemYapmadi)
                    return kayit;
            }

            foreach (var tur in siralama)
            {
                var kayit = SonKayit(tur);
                if (kayit != null && kayit.SatisSonucu == SatisSonucu.AliciCikmadi)
                    return kayit;
            }

            return null;
        }

        // Pazarlık'ta HİÇ alıcı çıkmadığı senaryoda, ilk pazarlık denemesinden itibaren 6 ay 15
        // gün (195 gün) sonraki son tarih - bu tarih geçtiğinde hâlâ alıcı yoksa araç vergi
        // dairesine iade edilmek üzere bekler (bkz. Asama, VergiDairesineIadeBekliyor).
        // Hiç pazarlık denemesi girilmemişse null döner.
        [NotMapped]
        public DateTime? PazarlikIadeSonTarihi
        {
            get
            {
                var ilkPazarlik = Satislar.Where(s => s.SatisTuru == SatisTuru.Pazarlik).OrderBy(s => s.Id).FirstOrDefault();
                return ilkPazarlik?.SatisTarihi.AddMonths(6).AddDays(15);
            }
        }

        // İki ihale arası fark: bir aşamayı kazanıp işlem yapmayan alıcıdan sonra yapılan
        // yeniden-satış denemesi GERÇEKTEN satılırsa (yeni bir alıcı bulunursa) ama bu
        // yeni bedel öncekinden DÜŞÜKSE, aradaki fark önceki (işlem yapmayan) alıcıdan
        // tahsil edilir (6183 sayılı Kanun Md. 85/86). Dosya bu durumda normal şekilde
        // "Satıldı" olarak kapanır; bu alan sadece ek bir tahsilat uyarısı amaçlıdır.
        [NotMapped]
        public (string KimdenTahsilEdilecek, decimal FarkTutari)? IkiIhaleArasiFark
        {
            get
            {
                var siralama = new[] { SatisTuru.BirinciSatis, SatisTuru.IkinciSatis, SatisTuru.Pazarlik, SatisTuru.Madde6183_86 };
                Satis? islemYapmayan = null;
                foreach (var tur in siralama)
                {
                    // Pazarlık'ta birden fazla deneme olabileceğinden en son girilen esas alınır.
                    var kayit = SonKayit(tur);
                    if (kayit == null) break;

                    if (kayit.SatisSonucu == SatisSonucu.AliciIslemYapmadi)
                    {
                        islemYapmayan = kayit;
                        continue;
                    }

                    if (kayit.SatisSonucu == SatisSonucu.Satildi)
                    {
                        if (islemYapmayan?.SatisBedeli.HasValue == true && kayit.SatisBedeli.HasValue
                            && kayit.SatisBedeli.Value < islemYapmayan.SatisBedeli.Value)
                        {
                            // İşlem yapmayan (kazanıp kaçan) alıcı, ihaleye katılırken zaten bir
                            // Teminat (%5) yatırmıştı; bu teminat kendisine iade edilmez, fark
                            // tutarına MAHSUP edilir - idarenin tahsil etmesi gereken asıl tutar,
                            // iki ihale arasındaki HAM farktan bu teminatın düşülmesiyle bulunur.
                            // Teminat farkı tamamen karşılıyorsa (ya da aşıyorsa) ayrıca tahsil
                            // edilecek bir fark kalmaz.
                            var hamFark = islemYapmayan.SatisBedeli.Value - kayit.SatisBedeli.Value;
                            var fark = hamFark - Teminat;
                            return fark > 0 ? (islemYapmayan.AliciAdiSoyadi ?? "-", fark) : null;
                        }
                        return null;
                    }

                    islemYapmayan = null; // AliciCikmadi - zincir kırılır, fark senaryosu oluşmaz.
                }
                return null;
            }
        }

        // Aşama rozetinin (badge) ekranlarda kullanılan rengi - tüm listelerde/detay
        // sayfasında tek, tutarlı bir görünüm için tek noktadan hesaplanır.
        [NotMapped]
        public string AsamaRozetSinifi
        {
            get
            {
                if (!Aktif) return "bg-secondary";
                return Asama switch
                {
                    SurecAsamasi.AliciyaTerkBekliyor => "bg-danger",
                    SurecAsamasi.VergiDairesineIadeBekliyor => "bg-danger",
                    SurecAsamasi.PazarlikBekliyor => "bg-warning text-dark",
                    SurecAsamasi.Madde6183_86Bekliyor => "bg-warning text-dark",
                    _ => "bg-info text-dark"
                };
            }
        }

        // Yukarıdaki Asama'nın ekranlarda gösterilen Türkçe karşılığı.
        [NotMapped]
        public string AsamaGorunen
        {
            get
            {
                if (Durum == DosyaDurumu.Satildi) return "Satıldı";
                if (Durum == DosyaDurumu.IptalEdildi) return "İptal Edildi";
                if (Durum == DosyaDurumu.IadeEdildi) return "İade Edildi";
                if (Durum == DosyaDurumu.Kapandi) return "Kapandı";
                if (Durum == DosyaDurumu.AliciyaTerkEdildi) return "Alıcıya Terk Edildi";
                if (Durum == DosyaDurumu.Silindi) return "Silindi";

                return Asama switch
                {
                    SurecAsamasi.BirinciSatisBekliyor => "1. Satış Bekliyor",
                    SurecAsamasi.IkinciSatisBekliyor => "2. Satış Bekliyor",
                    SurecAsamasi.PazarlikBekliyor => "Pazarlık Bekliyor",
                    SurecAsamasi.Madde6183_86Bekliyor => "6183/86 Bekliyor (Tek Satış)",
                    SurecAsamasi.AliciyaTerkBekliyor => "Alıcıya Terk Bekliyor",
                    SurecAsamasi.VergiDairesineIadeBekliyor => "Vergi Dairesine İade Bekliyor",
                    _ => "Süreç Tamamlandı (Satılamadı)"
                };
            }
        }

        // Ekranda / yazdırmada gösterilen Türkçe durum adı (ör. "Kayitli" -> "Aktif").
        [NotMapped]
        public string DurumGorunenAd => Durum switch
        {
            DosyaDurumu.Kayitli => "Aktif",
            DosyaDurumu.SatisaCikti => "Satışta",
            DosyaDurumu.Satildi => "Satıldı",
            DosyaDurumu.IptalEdildi => "İptal Edildi",
            DosyaDurumu.IadeEdildi => "İade Edildi",
            DosyaDurumu.Kapandi => "Kapandı",
            DosyaDurumu.AliciyaTerkEdildi => "Alıcıya Terk Edildi",
            DosyaDurumu.Silindi => "Silindi",
            _ => Durum.ToString()
        };

        // Genel liste ayrıştırması için: dosya süreci devam ediyorsa (kayıtlı / satışa çıktı)
        // AKTİF, süreç bir şekilde sonuçlanmışsa (satıldı / iptal / iade / kapandı) PASİF sayılır.
        // Satış sonucu "Satıldı" girilip kaydedildiği anda Durum=Satildi olur ve dosya PASİF'e düşer.
        [NotMapped]
        public bool Aktif => Durum == DosyaDurumu.Kayitli || Durum == DosyaDurumu.SatisaCikti;

        [NotMapped]
        public string GenelDurumGorunen => Aktif ? "Aktif" : "Pasif";

        // DurumGorunenAd rozetinin (badge) rengi - AsamaRozetSinifi ile aynı mantıkla,
        // tüm listelerde/detay sayfasında tek, tutarlı bir görünüm için tek noktadan
        // hesaplanır (ör. "Aktif" yeşil, "Satıldı" mavi, "İptal/İade Edildi" kırmızı).
        [NotMapped]
        public string DurumRozetSinifi => Durum switch
        {
            DosyaDurumu.Kayitli or DosyaDurumu.SatisaCikti => "bg-success",
            DosyaDurumu.Satildi => "bg-primary",
            DosyaDurumu.IptalEdildi or DosyaDurumu.IadeEdildi => "bg-danger",
            DosyaDurumu.Kapandi => "bg-secondary",
            DosyaDurumu.AliciyaTerkEdildi => "bg-dark",
            DosyaDurumu.Silindi => "bg-dark",
            _ => "bg-secondary"
        };
    }
}
