using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using AracSatisSistemi.Services;

namespace AracSatisSistemi.Controllers
{
    // KOMİSYON ÜYE GİRİŞ İŞLEMLERİ ekranı: belirli bir satış türü/tarihi/saatinde
    // ihaleyi yürütecek komisyonun (başkan + 3 üye) kaydedilmesi.
    public class KomisyonController : Controller
    {
        private readonly AppDbContext _db;
        public KomisyonController(AppDbContext db) => _db = db;

        private async Task DoldurListeler()
        {
            // Komisyon oturumu açılabilecek tarihler Yıllık Satış Takvimi'nden gelir (bkz.
            // SatisTakvimiController) - idarenin resmen belirlediği ihale günleri. Geçmiş
            // tarihler de listede kalır: 2. Satış'ın komisyon kaydı genelde 1. Satış'tan
            // günler sonra, tarih geçtikten sonra girildiğinden, yalnızca bugünden sonraki
            // tarihleri göstermek o tarihin takvimden tamamen kaybolmasına yol açıyordu.
            ViewBag.SatisGunleri = await _db.SatisTarihleri
                .OrderBy(t => t.Tarih)
                .Select(t => t.Tarih)
                .ToListAsync();

            // Her takvim tarihinde o tarihte 1./2. Satış'ını BEKLEYEN dosya sayısı - tarih
            // seçimi, Satış Takvimi'ndeki gibi gerçek bekleyen dosyalara bağlansın diye
            // (bkz. SatisTakvimiYardimcisi, Satış Takvimi ekranında da aynı sayılar kullanılır).
            var (birinciSayilari, ikinciSayilari, _, _) = await SatisTakvimiYardimcisi.PlanliDosyaSayilariGetir(_db);
            ViewBag.BirinciSatisSayilari = birinciSayilari;
            ViewBag.IkinciSatisSayilari = ikinciSayilari;

            // Yeni oturum formunda, aynı kişiler genelde her oturumda görev aldığı için
            // "Güncellemeler" ekranındaki varsayılan Komisyon Bilgileri öneri olarak doldurulur.
            ViewBag.VarsayilanKomisyon = await _db.KomisyonAyarlari.FirstOrDefaultAsync();

            // Pazarlık/6183-86 oturumu oluştururken, o oturumda hangi dosya(lar)ın görüşüleceğini
            // doğrudan seçebilmek için - bkz. Create POST, KomisyonOturumuDosya.
            ViewBag.PazarlikBekleyenDosyalar = await PazarlikDosyaYardimcisi.BekleyenDosyalariGetir(_db, SatisTuru.Pazarlik);
            ViewBag.Madde6183BekleyenDosyalar = await PazarlikDosyaYardimcisi.BekleyenDosyalariGetir(_db, SatisTuru.Madde6183_86);
        }

        // GET: /Komisyon - liste + yeni kayıt formu
        public async Task<IActionResult> Index()
        {
            await DoldurListeler();
            // SQLite, ORDER BY içinde TimeSpan tipini desteklemediğinden ikincil sıralama
            // (saat) istemci tarafında yapılır.
            var liste = (await _db.KomisyonOturumlari.ToListAsync())
                .OrderByDescending(k => k.SatisTarihi)
                .ThenByDescending(k => k.SatisSaati)
                .ToList();

            // Her oturuma bağlı dosyaları (varsa) tek seferde çekip Id'ye göre gruplayarak
            // View'a veriyoruz - bkz. Index.cshtml "İlgili Dosyalar" sütunu.
            var baglantilar = await _db.KomisyonOturumuDosyalari.ToListAsync();
            var dosyaIdleri = baglantilar.Select(b => b.DosyaId).Distinct().ToList();
            var dosyalar = await _db.Dosyalar.Where(d => dosyaIdleri.Contains(d.Id)).ToListAsync();
            ViewBag.OturumDosyalari = baglantilar
                .GroupBy(b => b.KomisyonOturumuId)
                .ToDictionary(g => g.Key, g => g.Select(b => dosyalar.FirstOrDefault(d => d.Id == b.DosyaId)).Where(d => d != null).Cast<Dosya>().ToList());

            return View(liste);
        }

        // "donus" - bu oluşturma işlemi Pazarlık ve 6183/86 ekranındaki gömülü formdan
        // tetiklendiyse, kullanıcı Komisyon İşlemleri'ne değil geldiği Pazarlık ekranına
        // geri döner (bkz. PazarlikController.Index, Views/Pazarlik/Index.cshtml).
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(KomisyonOturumu form, int[]? dosyaIdleri, string? donus = null)
        {
            IActionResult DonusSonucu() => donus == "Pazarlik" ? RedirectToAction(nameof(Index), "Pazarlik") : RedirectToAction(nameof(Index));

            if (!ModelState.IsValid)
            {
                TempData["Hata"] = "Lütfen tüm zorunlu alanları doldurun (Satış Türü, Tarihi, Saati, Başkan, 1 Nolu Üye ve 2 Nolu Üye). 3 Nolu Üye opsiyoneldir.";
                return DonusSonucu();
            }

            // Aynı satış türü/tarihi/saatinde ikinci bir oturum eklenirse, İhale Tutanağı/Satış
            // Kararı gibi ekranlarda hangi oturumun esas alınacağı belirsizleşir (bkz.
            // IhaleTutanagiCozucu.KomisyonBilgisi); bu yüzden burada engellenir.
            var cakisanVar = await _db.KomisyonOturumlari.AnyAsync(k =>
                k.SatisTuru == form.SatisTuru && k.SatisTarihi.Date == form.SatisTarihi.Date && k.SatisSaati == form.SatisSaati);
            if (cakisanVar)
            {
                TempData["Hata"] = $"{form.SatisTarihi:dd.MM.yyyy} tarihinde, {form.SatisSaati:hh\\:mm} saatinde, bu satış türü için zaten kayıtlı bir komisyon oturumu var. Aynı gün farklı bir oturum eklemek istiyorsanız farklı bir saat seçin.";
                return DonusSonucu();
            }

            _db.KomisyonOturumlari.Add(form);
            await _db.SaveChangesAsync();

            // Pazarlık/6183-86 için: bu oturumda görüşülecek dosya(lar) seçilmişse bağlantı
            // kaydedilir - bkz. Index (OturumDosyalari), Index.cshtml "Sonuç Gir" bağlantıları.
            if (dosyaIdleri != null && dosyaIdleri.Length > 0)
            {
                foreach (var dosyaId in dosyaIdleri)
                {
                    _db.KomisyonOturumuDosyalari.Add(new KomisyonOturumuDosya { KomisyonOturumuId = form.Id, DosyaId = dosyaId });
                }
                await _db.SaveChangesAsync();
            }

            TempData["Basari"] = $"{form.Id} nolu komisyon oturumu kaydedildi.";
            return DonusSonucu();
        }

        // "donus" - bu silme işlemi Pazarlık ve 6183/86 ekranındaki gömülü listeden
        // tetiklendiyse, kullanıcı Komisyon İşlemleri'ne değil geldiği Pazarlık ekranına
        // geri döner (bkz. PazarlikController.Index, Views/Pazarlik/Index.cshtml).
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, string? donus = null)
        {
            var kayit = await _db.KomisyonOturumlari.FindAsync(id);
            if (kayit != null)
            {
                var baglantilar = await _db.KomisyonOturumuDosyalari.Where(b => b.KomisyonOturumuId == id).ToListAsync();
                _db.KomisyonOturumuDosyalari.RemoveRange(baglantilar);
                _db.KomisyonOturumlari.Remove(kayit);
                await _db.SaveChangesAsync();
                TempData["Basari"] = $"{id} nolu komisyon oturumu silindi.";
            }
            return donus == "Pazarlik" ? RedirectToAction(nameof(Index), "Pazarlik") : RedirectToAction(nameof(Index));
        }
    }
}
