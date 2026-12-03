using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AracSatisSistemi.Models
{
    // SATIŞA İLİŞKİN BİLGİLER ekranına karşılık gelen entity.
    public class Satis
    {
        public int Id { get; set; }

        [Required]
        public int DosyaId { get; set; }
        public Dosya? Dosya { get; set; }

        [Display(Name = "Satış Türü")]
        public SatisTuru SatisTuru { get; set; }

        [Display(Name = "Satış Tarihi")]
        [DataType(DataType.Date)]
        public DateTime SatisTarihi { get; set; } = DateTime.Today;

        [Display(Name = "Satış Sonucu")]
        public SatisSonucu SatisSonucu { get; set; }

        // Yalnızca SatisSonucu = Satildi iken doldurulur (arayüzde JS ile açılır/kapanır).
        [Display(Name = "Satış Bedeli (TL)")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal? SatisBedeli { get; set; }

        [Display(Name = "Alıcı T.C. Kimlik No")]
        [StringLength(11, MinimumLength = 11, ErrorMessage = "Alıcı T.C. Kimlik No 11 haneli olmalıdır.")]
        [GecerliTCKN]
        public string? AliciTCKN { get; set; }

        [Display(Name = "Alıcı VKN")]
        [StringLength(10, MinimumLength = 10, ErrorMessage = "Alıcı VKN 10 haneli olmalıdır.")]
        [GecerliVKN]
        public string? AliciVKN { get; set; }

        [Display(Name = "Alıcı Adı Soyadı")]
        public string? AliciAdiSoyadi { get; set; }

        [Display(Name = "Adres")]
        public string? Adres { get; set; }

        [Display(Name = "Otoparka Giriş Tarihi")]
        [DataType(DataType.Date)]
        public DateTime? OtoparkaGirisTarihi { get; set; }

        // ---- ALICI ÖDEME BİLGİLERİ (Satış Bedeli girildikten sonra ayrıca doldurulur) ----
        [Display(Name = "Satın Alan Vekili")]
        public string? AliciVekili { get; set; }

        [Display(Name = "Satın Alan Ev/İş Telefonu")]
        public string? AliciTelefon { get; set; }

        // İhale (satış) tarihinden sonraki 3 iş günü (hafta sonu ve resmi tatiller hariç);
        // Alıcı Ödeme Bilgileri ekranında otomatik önerilir, gerekirse elle değiştirilebilir.
        [Display(Name = "Verilen Süre (Son Gün)")]
        [DataType(DataType.Date)]
        public DateTime? VerilenSure { get; set; }

        [Display(Name = "Faturayı Kesen Otopark Adı/Ünvanı")]
        public string? FaturayiKesenOtopark { get; set; }

        [Display(Name = "Çekici Bedeli (TL)")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal? CekiciBedeli { get; set; }

        // ---- HESAPLANAN ALANLAR ----
        // Vade: satış tarihinden itibaren 3 gün.
        [NotMapped]
        [Display(Name = "Vade")]
        public DateTime Vade => SatisTarihi.AddDays(3);

        // Giriş günü de otoparkta geçirilen bir gün sayıldığından (gün dahil hesap), iki
        // tarih arasındaki farka +1 eklenir - aksi halde 1 gün eksik hesaplanırdı.
        [NotMapped]
        public int OtoparkGunSayisi => OtoparkaGirisTarihi.HasValue
            ? Math.Max((SatisTarihi.Date - OtoparkaGirisTarihi.Value.Date).Days + 1, 0)
            : 0;

        // Ekranda / yazdırmada gösterilen Türkçe metinler.
        [NotMapped]
        public string SatisTuruGorunen => SatisTuru switch
        {
            SatisTuru.BirinciSatis => "1. Satış",
            SatisTuru.IkinciSatis => "2. Satış",
            SatisTuru.Pazarlik => "Pazarlık",
            SatisTuru.Madde6183_86 => "6183/86",
            _ => SatisTuru.ToString()
        };

        [NotMapped]
        public string SonucGorunen => SatisSonucu switch
        {
            SatisSonucu.Satildi => "Satıldı",
            SatisSonucu.AliciCikmadi => "Alıcı Çıkmadı",
            SatisSonucu.AliciIslemYapmadi => "Alıcı İşlem Yapmadı",
            _ => SatisSonucu.ToString()
        };
    }
}
