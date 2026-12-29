using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Models;

namespace AracSatisSistemi.Data
{
    // Bir dosyanın gösterilecek satışına (varsa "Satıldı" sonuçlanan, yoksa en son girilen)
    // ait mali özeti (KDV, Damga Vergisi, Toplam, Otopark Ücreti, Kalan Tutar) hesaplar.
    // Hem Yazışma ekranında hem de Tutanak ve Raporlar'daki Araç Satış Kararı belgesinde
    // aynı tek hesaplama kaynağı kullanılsın diye buraya alındı.
    public record SatisMaliOzet(
        Dosya Dosya,
        Satis? Satis,
        decimal SatisBedeli,
        decimal KdvTutari,
        decimal DvTutari,
        decimal ToplamTutar,
        decimal OtoparkTutari,
        decimal CekiciBedeli,
        decimal KalanTutar,
        DateTime TahsilTarihi,
        bool OtoparkTavaniUygulandiMi);

    public static class SatisMaliOzetHesaplayici
    {
        public static async Task<SatisMaliOzet?> Getir(AppDbContext db, string dosyaNo)
        {
            var dosya = await db.Dosyalar.Include(d => d.Satislar).Include(d => d.IptalIade).FirstOrDefaultAsync(d => d.DosyaNo == dosyaNo);
            if (dosya == null) return null;
            return await Getir(db, dosya);
        }

        public static async Task<SatisMaliOzet> Getir(AppDbContext db, Dosya dosya)
        {
            // Gösterilecek satış kaydı: varsa "Satıldı" sonuçlanan, yoksa en son girilen.
            var satis = dosya.Satislar.FirstOrDefault(s => s.SatisSonucu == SatisSonucu.Satildi)
                ?? dosya.Satislar.OrderByDescending(s => s.SatisTarihi).FirstOrDefault();

            var genelAyar = await db.GenelAyarlar.FirstOrDefaultAsync() ?? new GenelAyar();
            var aracCinsi = await db.AracCinsleri.FirstOrDefaultAsync(c => c.Ad == dosya.AracCinsi);
            // Dosyaya özel elle seçilmiş bir otopark kategorisi varsa (bkz.
            // Dosya.OtoparkKategorisiOverride), Araç Cinsi'nin kendi kategorisinin önüne geçer.
            var kategori = dosya.OtoparkKategorisiOverride ?? aracCinsi?.OtoparkKategorisi ?? OtoparkAracKategorisi.KucukArac;

            // Çekici bedeli henüz Alıcı Ödeme Bilgileri ekranından girilmemişse (bu ekran
            // satıştan sonra, Yazışma/Araç Satış Kararı'ndan DAHA GEÇ doldurulabilir), dosyada
            // "Çekici Var" işaretliyse sabit kategori ücreti geçici olarak (DB'ye kaydetmeden,
            // yalnızca bu istek için) kullanılır - aksi halde buradan üretilen otopark tutarı
            // ve Yazışma belgelerindeki çekici ücreti satırı hep 0 TL görünürdü.
            if (satis != null && satis.CekiciBedeli == null && dosya.CekiciVar)
            {
                satis.CekiciBedeli = genelAyar.CekiciUcreti(kategori);
            }

            decimal satisBedeli = satis?.SatisBedeli ?? 0m;
            decimal kdvTutari = Math.Round(satisBedeli * dosya.KdvOrani / 100m, 2);
            decimal dvTutari = Math.Round(satisBedeli * dosya.DamgaVergisiOrani / 1000m, 2);
            decimal toplamTutar = satisBedeli + kdvTutari + dvTutari;
            decimal cekiciBedeli = satis?.CekiciBedeli ?? 0m;
            decimal otoparkUcretiHam = satis != null
                ? OtoparkHesaplayici.OtoparkUcretiHesapla(satis.OtoparkGunSayisi, kategori, genelAyar)
                : 0m;
            decimal otoparkTutari = satis != null
                ? OtoparkHesaplayici.OtoparkTavaniUygula(otoparkUcretiHam, cekiciBedeli, satis.SatisBedeli)
                : 0m;
            // Satış Kararı'nda otopark+çekici toplamının %30 tavanına takılıp takılmadığını
            // (ve dolayısıyla Otopark Ücreti'nin neden bu rakamı gösterdiğini) açıklayabilmek
            // için - bkz. Views/TutanakRapor/SatisKarari.cshtml.
            bool tavanUygulandi = satis != null && otoparkTutari < otoparkUcretiHam + cekiciBedeli;
            // İdarenin mali ilişkisi yalnızca otoparkladır: otopark+çekici toplamı (tavana
            // vurulmuş olarak) TAMAMEN otoparkTutari'ne yansır, çekici bedeli ayrıca
            // gösterilmez/düşülmez (bkz. OtoparkHesaplayici.OtoparkTavaniUygula).
            decimal kalanTutar = satisBedeli - otoparkTutari;

            // Alıcı Ödeme Bilgileri ekranından henüz "Verilen Süre" girilmemişse, Yazışma
            // belgelerinde ve Satış Kararı'nda gösterilecek tahsil/vade tarihi önerisi burada
            // da (AliciOdemeController.Gir'deki ile birebir aynı) IhaleTarihHesaplayici.IsGunuEkle
            // ile hesaplanır: satış tarihinden itibaren 3 gün sayılır (hafta sonu/resmi tatil
            // de sayılan günlere dahildir), yalnızca bulunan bu son gün hafta sonuna/resmi
            // tatile denk gelirse bir sonraki iş gününe ertelenir.
            DateTime tahsilTarihi;
            if (satis?.VerilenSure.HasValue == true)
            {
                tahsilTarihi = satis.VerilenSure.Value;
            }
            else if (satis != null)
            {
                var resmiTatiller = await db.ResmiTatiller.Select(t => t.Tarih.Date).ToListAsync();
                tahsilTarihi = IhaleTarihHesaplayici.IsGunuEkle(satis.SatisTarihi, 3, resmiTatiller);
            }
            else
            {
                tahsilTarihi = dosya.KayitTarihi.AddDays(3);
            }

            // Çekici Bedeli artık Satış Kararı/Yazışma'da gerçek (girilmiş veya kategori
            // varsayılanı) tutarıyla gösteriliyor - kullanıcı talebi: idare bu tutarı ayrıca
            // tahsil etmese de belgede "0,00 TL" yazması kafa karıştırıyordu. KalanTutar zaten
            // otoparkTutari üzerinden (tavana vurulmuş toplamla) hesaplandığından burada ayrıca
            // düşülmüyor - aksi halde çift sayılırdı.
            return new SatisMaliOzet(dosya, satis, satisBedeli, kdvTutari, dvTutari, toplamTutar, otoparkTutari, cekiciBedeli, kalanTutar, tahsilTarihi, tavanUygulandi);
        }
    }
}
