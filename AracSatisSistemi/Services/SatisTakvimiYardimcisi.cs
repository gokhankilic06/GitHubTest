using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;

namespace AracSatisSistemi.Services
{
    // Satış Takvimi görünümü (SatisTakvimi/Index ve Ayarlar/Index'teki gömülü takvim)
    // tarafından ortak kullanılan yardımcı hesaplamalar.
    public static class SatisTakvimiYardimcisi
    {
        // Her takvim tarihi için o tarihte 1./2. Satış'ını BEKLEYEN (henüz sonucu
        // girilmemiş) dosya sayısını hesaplar; takvimi "Satış Sonuçlarını Gir" akışına
        // doğrudan bağlayan sayaç + bağlantı için kullanılır. Pazarlık ve 6183/86'nın ise
        // (1./2. Satış'ın aksine) sabit bir takvim tarihi yoktur - dosyalar tek bir havuzda
        // kümülatif birikir (bkz. PazarlikController) - bu yüzden bunlar için tarihe göre
        // değil, toplam bekleyen dosya sayısı olarak dönülür.
        public static async Task<(Dictionary<DateTime, int> Birinci, Dictionary<DateTime, int> Ikinci, int PazarlikSayisi, int Madde6183Sayisi)> PlanliDosyaSayilariGetir(AppDbContext db)
        {
            var aktifDosyalar = await db.Dosyalar.Include(d => d.Satislar)
                .Where(d => d.Durum == DosyaDurumu.Kayitli || d.Durum == DosyaDurumu.SatisaCikti)
                .ToListAsync();

            var birinci = aktifDosyalar.Where(d => d.Asama == Dosya.SurecAsamasi.BirinciSatisBekliyor)
                .GroupBy(d => d.Satis1Tarihi.Date)
                .ToDictionary(g => g.Key, g => g.Count());
            var ikinci = aktifDosyalar.Where(d => d.Asama == Dosya.SurecAsamasi.IkinciSatisBekliyor)
                .GroupBy(d => d.Satis2Tarihi.Date)
                .ToDictionary(g => g.Key, g => g.Count());
            var pazarlikSayisi = aktifDosyalar.Count(d => d.Asama == Dosya.SurecAsamasi.PazarlikBekliyor);
            var madde6183Sayisi = aktifDosyalar.Count(d => d.Asama == Dosya.SurecAsamasi.Madde6183_86Bekliyor);

            return (birinci, ikinci, pazarlikSayisi, madde6183Sayisi);
        }
    }
}
