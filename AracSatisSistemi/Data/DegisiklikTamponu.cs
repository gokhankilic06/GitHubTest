namespace AracSatisSistemi.Data
{
    // İstek bazlı (scoped) tampon: AppDbContext.SaveChanges, kaydetmeden hemen önce
    // ChangeTracker'dan tespit ettiği alan değişikliklerini (eski -> yeni değer) buraya
    // yazar; IslemKaydiFiltresi de isteğin sonunda bunları okuyup IslemKaydi.Detay'a
    // ekler. Böylece denetim izinde sadece "hangi işlem yapıldı" değil, "hangi alan
    // hangi değerden hangi değere değişti" bilgisi de yer alır.
    public class DegisiklikTamponu
    {
        public List<string> Degisiklikler { get; } = new();
    }
}
