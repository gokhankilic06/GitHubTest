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
        public static async Task<List<Dosya>> Getir(AppDbContext db, SatisTuru tur, DateTime tarih)
        {
            var asamaBeklenen = tur == SatisTuru.IkinciSatis
                ? Dosya.SurecAsamasi.IkinciSatisBekliyor
                : Dosya.SurecAsamasi.BirinciSatisBekliyor;

            var aktifDosyalar = await db.Dosyalar.Include(d => d.Satislar)
                .Where(d => d.Durum == DosyaDurumu.Kayitli || d.Durum == DosyaDurumu.SatisaCikti)
                .ToListAsync();

            return aktifDosyalar
                .Where(d => d.Asama == asamaBeklenen
                    && (tur == SatisTuru.IkinciSatis ? d.Satis2Tarihi.Date : d.Satis1Tarihi.Date) == tarih.Date)
                .OrderBy(d => d.DosyaNo)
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
