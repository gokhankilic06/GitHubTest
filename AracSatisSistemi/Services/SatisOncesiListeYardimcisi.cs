using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;

namespace AracSatisSistemi.Services
{
    // "Satış Öncesi Liste" ekranı için: belirli bir 1./2. Satış tarihinde o türü
    // BEKLEYEN (henüz sonucu girilmemiş) dosyaları getirir - idarenin ihaleden önce
    // komisyona dağıttığı kağıt listeyle birebir aynı amaca hizmet eder (bkz.
    // kullanıcının paylaştığı örnek çıktı).
    public static class SatisOncesiListeYardimcisi
    {
        // "tarih": 1./2. Satış için dosyaları o tarihte bekleyenlerle SINIRLAR (Satis1Tarihi/
        // Satis2Tarihi karşılaştırılır). Pazarlık ve 6183/86'nın ise (IhaleTutanagiCozucu'daki
        // aynı kural) sabit bir takvim tarihi yoktur - tek bir havuzda kümülatif birikir -
        // bu yüzden bu iki türde "tarih" sadece çıktının başlığında gösterilecek (komisyona
        // dağıtılan kağıdın üstüne yazılacak) tarihtir, dosyaları filtrelemez: o an havuzda
        // bekleyen TÜM dosyalar listelenir.
        public static async Task<List<Dosya>> Getir(AppDbContext db, SatisTuru tur, DateTime tarih)
        {
            var asamaBeklenen = tur switch
            {
                SatisTuru.IkinciSatis => Dosya.SurecAsamasi.IkinciSatisBekliyor,
                SatisTuru.Pazarlik => Dosya.SurecAsamasi.PazarlikBekliyor,
                SatisTuru.Madde6183_86 => Dosya.SurecAsamasi.Madde6183_86Bekliyor,
                _ => Dosya.SurecAsamasi.BirinciSatisBekliyor
            };

            var aktifDosyalar = await db.Dosyalar.Include(d => d.Satislar)
                .Where(d => d.Durum == DosyaDurumu.Kayitli || d.Durum == DosyaDurumu.SatisaCikti)
                .ToListAsync();

            var havuzTuru = tur == SatisTuru.Pazarlik || tur == SatisTuru.Madde6183_86;
            var filtrelenmis = aktifDosyalar
                .Where(d => d.Asama == asamaBeklenen
                    && (havuzTuru || (tur == SatisTuru.IkinciSatis ? d.Satis2Tarihi.Date : d.Satis1Tarihi.Date) == tarih.Date));

            // Teminat yalnızca Çarşamba günleri yapılan resmi ihale satışlarında (1./2. Satış,
            // 6183/86 Tek Satış) aranır; Pazarlık herhangi bir gün yapılabildiğinden teminat
            // kavramı pazarlıkta uygulanmaz (bkz. kullanıcı açıklaması). Bu yüzden teminatsız
            // (Muhammen Bedeli 10.000 TL ve altı) dosyaların listenin en üstüne alınması da
            // yalnızca teminatın anlamlı olduğu türlerde yapılır.
            if (tur == SatisTuru.Pazarlik)
                return filtrelenmis.OrderBy(d => d.DosyaNo).ToList();

            return filtrelenmis
                .OrderBy(d => d.Teminat == 0m ? 0 : 1)
                .ThenBy(d => d.DosyaNo)
                .ToList();
        }

        // Dosya Detayı/Satış Listesi'nde de kullanılan "{ModelYılı} {Marka} / {Tipi} ({Cins})"
        // adlandırma deseniyle aynı - bkz. PazarlikController.ListeExcelIndir.
        public static string AracAdiGorunen(Dosya d) =>
            string.IsNullOrWhiteSpace(d.AracTipi)
                ? $"{d.ModelYili} {d.AracMarkasi} ({d.AracCinsi})"
                : $"{d.ModelYili} {d.AracMarkasi} / {d.AracTipi} ({d.AracCinsi})";
    }
}
