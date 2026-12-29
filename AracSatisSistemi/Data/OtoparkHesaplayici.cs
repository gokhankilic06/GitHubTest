using AracSatisSistemi.Models;

namespace AracSatisSistemi.Data
{
    // Araç kategorisi ve otoparkta kalınan gün sayısına göre kademeli otopark ücreti hesabı.
    // İlk 180 gün (6 ay) "6 Aya Kadar" günlük ücreti, kalan günler "6 Aydan Sonra" (genelde
    // ilkin yarısı) günlük ücreti üzerinden hesaplanır.
    public static class OtoparkHesaplayici
    {
        private const int AltiAyGunSayisi = 180;

        public static decimal OtoparkUcretiHesapla(int gunSayisi, OtoparkAracKategorisi kategori, GenelAyar tarife)
        {
            if (gunSayisi <= 0) return 0m;

            var (ilkDonemUcret, ikinciDonemUcret) = tarife.OtoparkTarifesi(kategori);

            if (gunSayisi <= AltiAyGunSayisi)
            {
                return gunSayisi * ilkDonemUcret;
            }

            var ilkDonemToplam = AltiAyGunSayisi * ilkDonemUcret;
            var ikinciDonemToplam = (gunSayisi - AltiAyGunSayisi) * ikinciDonemUcret;
            return ilkDonemToplam + ikinciDonemToplam;
        }

        // Otopark ücreti + çekici ücretinin (varsa) tam sayıya yuvarlanmış toplamı.
        public static decimal SonucHesapla(decimal otoparkUcreti, decimal cekiciUcreti)
            => Math.Round(otoparkUcreti + cekiciUcreti, 0, MidpointRounding.AwayFromZero);

        // İdare talimatı: otopark ücreti + çekici ücreti toplamı, satış bedelinin %30'unu
        // aşamaz. İdarenin mali ilişkisi yalnızca OTOPARK ile kurulur (çekici bedeli otoparkın
        // kendi iç maliyetidir, idare tarafından AYRICA TAHSİL EDİLMEZ) - bu yüzden otopark+çekici
        // toplamı tavana vurulup TAMAMI "Otopark Ücreti" olarak tahsil edilir (bkz.
        // SatisMaliOzetHesaplayici, OtoparkTavaniUygula). Çekici bedeli yine de Satış
        // Kararı/Yazışma'da kendi satırında BİLGİ AMAÇLI olarak (gerçek/varsayılan tutarıyla,
        // "0,00 TL" değil) ayrıca gösterilir - kullanıcı talebi: belgede hep "0,00 TL" yazması
        // kafa karıştırıyordu. Satış bedeli henüz belli değilse (satış sonucu girilmemiş) sınır
        // uygulanmaz.
        public const decimal OtoparkCekiciTavanOrani = 0.30m;

        public static decimal OtoparkTavaniUygula(decimal hamOtoparkUcreti, decimal cekiciUcreti, decimal? satisBedeli)
        {
            var toplamHam = hamOtoparkUcreti + cekiciUcreti;
            if (!satisBedeli.HasValue) return toplamHam;
            var tavan = satisBedeli.Value * OtoparkCekiciTavanOrani;
            return Math.Min(toplamHam, tavan);
        }

        // Bir Satış kaydının GERÇEK (kademeli, araç kategorisine göre, %30 tavanı uygulanmış)
        // otopark ücreti. Alıcı Ödeme Bilgileri / Satış Sonucu Gir / Yazışma ekranlarındaki
        // hesaplamayla tutarlı tek sonuç üretmesi için Excel/Access yedekleme ve Dosya
        // Detayı gibi raporlama noktalarında da Satis.OtoparkUcretiToplam (eski, düz günlük
        // ücretli hesaplama) yerine bu metot kullanılmalıdır.
        //
        // "cekiciVar": dosyada Çekici Var işaretli ama Alıcı Ödeme Bilgileri'nden çekici
        // bedeli henüz girilmemişse (satis.CekiciBedeli == null), %30 tavanı hesabında
        // kategori sabit tarifesi geçici olarak kullanılır - aksi halde bu ekranlar, çekici
        // bedeli girilene kadar Yazışma/Satış Kararı'ndan FARKLI (daha yüksek) bir otopark
        // ücreti gösterirdi (bkz. SatisMaliOzetHesaplayici.Getir'deki aynı kural).
        //
        // "kategoriOverride": Araç Cinsi'nin kendi kategorisi yerine, bu dosyaya özel elle
        // seçilmiş bir kategori varsa (bkz. Dosya.OtoparkKategorisiOverride) o kullanılır -
        // ör. tipik örneklerinden küçük kalan bir kamyonet, "Küçük Araç" tarifesinden
        // ücretlendirilebilsin diye.
        public static decimal GercekOtoparkUcreti(Satis satis, string? aracCinsi, IReadOnlyDictionary<string, OtoparkAracKategorisi> kategoriSozlugu, GenelAyar tarife, bool cekiciVar = false, OtoparkAracKategorisi? kategoriOverride = null)
        {
            var kategori = kategoriOverride ?? (aracCinsi != null && kategoriSozlugu.TryGetValue(aracCinsi, out var k)
                ? k
                : OtoparkAracKategorisi.KucukArac);
            var cekiciBedeli = satis.CekiciBedeli ?? (cekiciVar ? tarife.CekiciUcreti(kategori) : 0m);
            var hamOtopark = OtoparkUcretiHesapla(satis.OtoparkGunSayisi, kategori, tarife);
            return OtoparkTavaniUygula(hamOtopark, cekiciBedeli, satis.SatisBedeli);
        }
    }
}
