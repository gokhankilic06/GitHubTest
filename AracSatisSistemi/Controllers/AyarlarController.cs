using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Data;
using AracSatisSistemi.Models;
using AracSatisSistemi.Services;
using ClosedXML.Excel;

namespace AracSatisSistemi.Controllers
{
    public class AyarlarController : Controller
    {
        private readonly AppDbContext _db;
        public AyarlarController(AppDbContext db) => _db = db;

        public async Task<IActionResult> Index()
        {
            ViewBag.Komisyon = await _db.KomisyonAyarlari.FirstOrDefaultAsync();
            ViewBag.GenelAyar = await _db.GenelAyarlar.FirstOrDefaultAsync();
            ViewBag.Markalar = await _db.AracMarkalari.OrderBy(a => a.Ad).ToListAsync();
            ViewBag.AracModelleri = await _db.AracModelleri.OrderBy(a => a.MarkaAdi).ThenBy(a => a.Ad).ToListAsync();
            ViewBag.Cinsler = await _db.AracCinsleri.OrderBy(a => a.Ad).ToListAsync();
            ViewBag.VergiDaireleri = await _db.VergiDaireleri.OrderBy(a => a.Sehir).ThenBy(a => a.Ad).ToListAsync();
            ViewBag.Renkler = await _db.AracRenkleri.OrderBy(a => a.Ad).ToListAsync();
            ViewBag.ResmiTatiller = await _db.ResmiTatiller.OrderBy(t => t.Tarih).ToListAsync();
            ViewBag.Kullanicilar = await _db.Kullanicilar.OrderBy(k => k.KullaniciAdi).ToListAsync();

            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> KomisyonGuncelle(KomisyonAyari form)
        {
            // Seçmeli listede boş bırakılan bir alan model binding tarafından null'a
            // dönüştürülür (ConvertEmptyStringToNull); Baskan/Uye1-3 NOT NULL olduğundan
            // burada boş string'e çevrilir.
            form.Baskan ??= string.Empty;
            form.Uye1 ??= string.Empty;
            form.Uye2 ??= string.Empty;
            form.Uye3 ??= string.Empty;

            var kayit = await _db.KomisyonAyarlari.FirstOrDefaultAsync();
            if (kayit == null) { kayit = form; _db.KomisyonAyarlari.Add(kayit); }
            else
            {
                kayit.Baskan = form.Baskan;
                kayit.Uye1 = form.Uye1;
                kayit.Uye2 = form.Uye2;
                kayit.Uye3 = form.Uye3;
            }
            await _db.SaveChangesAsync();
            TempData["Basari"] = "Komisyon bilgileri güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TarifeGuncelle(
            decimal KucukArac6AyaKadar, decimal KucukArac6AydanSonra,
            decimal MinibusKamyonet6AyaKadar, decimal MinibusKamyonet6AydanSonra,
            decimal BuyukArac6AyaKadar, decimal BuyukArac6AydanSonra,
            decimal Motor6AyaKadar, decimal Motor6AydanSonra,
            decimal KucukAracCekiciUcreti, decimal MinibusKamyonetCekiciUcreti,
            decimal BuyukAracCekiciUcreti, decimal MotorCekiciUcreti)
        {
            // Bu action artık yalnızca bu 12 tutarı parametre olarak alıyor (tüm GenelAyar
            // modelini DEĞİL) - aksi halde, bu formda artık bulunmayan MaksimumModelYili gibi
            // (ayrı bir forma taşındı, bkz. ModelYiliGuncelle) zorunlu value-type alanlar
            // eksik geldiği için ModelState her zaman geçersiz sayılıp hiçbir şey
            // kaydedilemiyordu. Herhangi bir alan (ör. elle silinmiş/hatalı yazılmış bir tutar)
            // ayrıştırılamazsa ModelState geçersiz olur; bu durumda kayıt YAPILMAZ ki o alan
            // sessizce 0 (sıfır) olarak kaydedilmesin - kullanıcıya hangi alanın hatalı olduğu
            // bildirilir.
            if (!ModelState.IsValid)
            {
                var hatali = string.Join(", ", ModelState.Where(m => m.Value?.Errors.Count > 0).Select(m => m.Key));
                TempData["Hata"] = $"Şu alan(lar)da geçersiz değer var, hiçbir şey kaydedilmedi: {hatali}";
                return RedirectToAction(nameof(Index));
            }

            var kayit = await _db.GenelAyarlar.FirstOrDefaultAsync();
            if (kayit == null) { kayit = new GenelAyar(); _db.GenelAyarlar.Add(kayit); }
            kayit.KucukArac6AyaKadar = KucukArac6AyaKadar;
            kayit.KucukArac6AydanSonra = KucukArac6AydanSonra;
            kayit.MinibusKamyonet6AyaKadar = MinibusKamyonet6AyaKadar;
            kayit.MinibusKamyonet6AydanSonra = MinibusKamyonet6AydanSonra;
            kayit.BuyukArac6AyaKadar = BuyukArac6AyaKadar;
            kayit.BuyukArac6AydanSonra = BuyukArac6AydanSonra;
            kayit.Motor6AyaKadar = Motor6AyaKadar;
            kayit.Motor6AydanSonra = Motor6AydanSonra;
            kayit.KucukAracCekiciUcreti = KucukAracCekiciUcreti;
            kayit.MinibusKamyonetCekiciUcreti = MinibusKamyonetCekiciUcreti;
            kayit.BuyukAracCekiciUcreti = BuyukAracCekiciUcreti;
            kayit.MotorCekiciUcreti = MotorCekiciUcreti;
            await _db.SaveChangesAsync();
            TempData["Basari"] = "Otopark ve çekici ücret tarifesi güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ModelYiliGuncelle(int maksimumModelYili)
        {
            var kayit = await _db.GenelAyarlar.FirstOrDefaultAsync();
            if (kayit == null) { kayit = new GenelAyar(); _db.GenelAyarlar.Add(kayit); }
            kayit.MaksimumModelYili = maksimumModelYili;
            await _db.SaveChangesAsync();
            TempData["Basari"] = "Model Yılı Üst Sınırı güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
        public async Task<IActionResult> DavetKoduGuncelle(string? davetKodu)
        {
            var kayit = await _db.GenelAyarlar.FirstOrDefaultAsync();
            if (kayit == null) { kayit = new GenelAyar(); _db.GenelAyarlar.Add(kayit); }
            kayit.DavetKodu = string.IsNullOrWhiteSpace(davetKodu) ? null : davetKodu.Trim();
            await _db.SaveChangesAsync();
            TempData["Basari"] = kayit.DavetKodu == null
                ? "Davet kodu kaldırıldı; \"Kayıt Ol\" ekranı artık kapalı."
                : "Davet kodu güncellendi.";
            return RedirectToAction(nameof(Index));
        }

        // ---- Basit liste ekle/sil işlemleri (marka, cins, vergi dairesi, otopark) ----
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkaEkle(string ad)
        {
            if (!string.IsNullOrWhiteSpace(ad)) { _db.AracMarkalari.Add(new AracMarkasi { Ad = ad.Trim() }); await _db.SaveChangesAsync(); }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkaSil(int id)
        {
            var kayit = await _db.AracMarkalari.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));

            // Kullanımdaki bir marka silinirse, o markayı kullanan eski dosyaların Düzenle
            // ekranındaki açılır listede markası artık görünmez (seçim boş kalır) - veri
            // kaybolmaz ama kafa karıştırır; bu yüzden kullanımdayken silinmesi engellenir.
            if (await _db.Dosyalar.AnyAsync(d => d.AracMarkasi == kayit.Ad))
            {
                TempData["Hata"] = $"\"{kayit.Ad}\" markası en az bir dosyada kullanılıyor, bu yüzden silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _db.AracMarkalari.Remove(kayit);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ModelEkle(string marka, string ad)
        {
            if (!string.IsNullOrWhiteSpace(marka) && !string.IsNullOrWhiteSpace(ad))
            {
                _db.AracModelleri.Add(new AracModeli { MarkaAdi = marka.Trim(), Ad = ad.Trim() });
                await _db.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ModelSil(int id)
        {
            var kayit = await _db.AracModelleri.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));

            if (await _db.Dosyalar.AnyAsync(d => d.AracMarkasi == kayit.MarkaAdi && d.AracTipi == kayit.Ad))
            {
                TempData["Hata"] = $"\"{kayit.MarkaAdi} / {kayit.Ad}\" modeli en az bir dosyada kullanılıyor, bu yüzden silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _db.AracModelleri.Remove(kayit);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CinsEkle(string ad, OtoparkAracKategorisi otoparkKategorisi)
        {
            if (!string.IsNullOrWhiteSpace(ad))
            {
                _db.AracCinsleri.Add(new AracCinsi { Ad = ad.Trim(), OtoparkKategorisi = otoparkKategorisi });
                await _db.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CinsSil(int id)
        {
            var kayit = await _db.AracCinsleri.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));

            if (await _db.Dosyalar.AnyAsync(d => d.AracCinsi == kayit.Ad))
            {
                TempData["Hata"] = $"\"{kayit.Ad}\" cinsi en az bir dosyada kullanılıyor, bu yüzden silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _db.AracCinsleri.Remove(kayit);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // Bir araç cinsinin otopark ücret kategorisini günceller (ör. "Kamyon" için Büyük Araç).
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CinsKategoriGuncelle(int id, OtoparkAracKategorisi otoparkKategorisi)
        {
            var kayit = await _db.AracCinsleri.FindAsync(id);
            if (kayit != null)
            {
                kayit.OtoparkKategorisi = otoparkKategorisi;
                await _db.SaveChangesAsync();
                TempData["Basari"] = $"\"{kayit.Ad}\" için otopark kategorisi güncellendi.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> VergiDairesiEkle(string ad, string sehir)
        {
            if (!string.IsNullOrWhiteSpace(ad) && !string.IsNullOrWhiteSpace(sehir))
            {
                _db.VergiDaireleri.Add(new VergiDairesiKaydi { Ad = ad.Trim(), Sehir = sehir.Trim() });
                await _db.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        // Türkiye genelindeki hazır vergi dairesi listesini (eksik olanları) veritabanına yükler.
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> VergiDaireleriTamListeyiYukle()
        {
            var mevcutlar = await _db.VergiDaireleri
                .Select(x => x.Sehir + "|" + x.Ad)
                .ToListAsync();
            var mevcutSet = mevcutlar.ToHashSet();

            var eksikler = SeedData.JsonOku<VergiDairesiVerisi>("VergiDaireleri.json")
                .Where(x => !mevcutSet.Contains(x.Sehir + "|" + x.Ad))
                .Select(x => new VergiDairesiKaydi { Ad = x.Ad, Sehir = x.Sehir })
                .ToList();

            if (eksikler.Count > 0)
            {
                _db.VergiDaireleri.AddRange(eksikler);
                await _db.SaveChangesAsync();
                TempData["Basari"] = $"{eksikler.Count} yeni vergi dairesi eklendi.";
            }
            else
            {
                TempData["Basari"] = "Tüm liste zaten yüklü.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> VergiDairesiSil(int id)
        {
            var kayit = await _db.VergiDaireleri.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));

            if (await _db.Dosyalar.AnyAsync(d => d.VergiDairesiAdi == kayit.Ad || d.AlacakliVergiDairesi == kayit.Ad))
            {
                TempData["Hata"] = $"\"{kayit.Ad}\" en az bir dosyada (vergi dairesi veya alacaklı vergi dairesi olarak) kullanılıyor, bu yüzden silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _db.VergiDaireleri.Remove(kayit);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RenkEkle(string ad)
        {
            if (!string.IsNullOrWhiteSpace(ad)) { _db.AracRenkleri.Add(new AracRengi { Ad = ad.Trim() }); await _db.SaveChangesAsync(); }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RenkSil(int id)
        {
            var kayit = await _db.AracRenkleri.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));

            if (await _db.Dosyalar.AnyAsync(d => d.Renk == kayit.Ad))
            {
                TempData["Hata"] = $"\"{kayit.Ad}\" rengi en az bir dosyada kullanılıyor, bu yüzden silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _db.AracRenkleri.Remove(kayit);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ResmiTatilEkle(DateTime tarih, string? aciklama)
        {
            if (!await _db.ResmiTatiller.AnyAsync(t => t.Tarih == tarih.Date))
            {
                _db.ResmiTatiller.Add(new ResmiTatil { Tarih = tarih.Date, Aciklama = aciklama });
                await _db.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ResmiTatilSil(int id)
        {
            var kayit = await _db.ResmiTatiller.FindAsync(id);
            if (kayit != null) { _db.ResmiTatiller.Remove(kayit); await _db.SaveChangesAsync(); }
            return RedirectToAction(nameof(Index));
        }

        // ---- KULLANICILAR (giriş güvenliği) ----
        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
        public async Task<IActionResult> KullaniciEkle(string kullaniciAdi, string sifre, string? adSoyad, bool admin)
        {
            kullaniciAdi = (kullaniciAdi ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(kullaniciAdi) || string.IsNullOrWhiteSpace(sifre))
            {
                TempData["Hata"] = "Kullanıcı adı ve şifre zorunludur.";
                return RedirectToAction(nameof(Index));
            }
            if (sifre.Length < 6)
            {
                TempData["Hata"] = "Şifre en az 6 karakter olmalıdır.";
                return RedirectToAction(nameof(Index));
            }
            if (await _db.Kullanicilar.AnyAsync(k => k.KullaniciAdi == kullaniciAdi))
            {
                TempData["Hata"] = $"\"{kullaniciAdi}\" kullanıcı adı zaten kayıtlı.";
                return RedirectToAction(nameof(Index));
            }

            var kullanici = new Kullanici { KullaniciAdi = kullaniciAdi, AdSoyad = string.IsNullOrWhiteSpace(adSoyad) ? null : adSoyad.Trim(), Admin = admin };
            var hasher = new PasswordHasher<Kullanici>();
            kullanici.SifreHash = hasher.HashPassword(kullanici, sifre);
            _db.Kullanicilar.Add(kullanici);
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"\"{kullaniciAdi}\" kullanıcısı eklendi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
        public async Task<IActionResult> KullaniciAdminDegistir(int id, bool admin)
        {
            var kayit = await _db.Kullanicilar.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));

            // Admin yetkisi kaldırılan son admin olursa, Kullanıcılar bölümüne ve
            // istatistik sayfasına bir daha kimse erişemez.
            if (!admin && kayit.Admin && await _db.Kullanicilar.CountAsync(k => k.Admin) <= 1)
            {
                TempData["Hata"] = "Son admin kullanıcının yetkisi kaldırılamaz.";
                return RedirectToAction(nameof(Index));
            }

            kayit.Admin = admin;
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"\"{kayit.KullaniciAdi}\" kullanıcısı {(admin ? "admin yapıldı" : "admin yetkisi kaldırıldı")}.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
        public async Task<IActionResult> KullaniciSifreSifirla(int id, string yeniSifre)
        {
            var kayit = await _db.Kullanicilar.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));
            if (string.IsNullOrWhiteSpace(yeniSifre) || yeniSifre.Length < 6)
            {
                TempData["Hata"] = "Yeni şifre en az 6 karakter olmalıdır.";
                return RedirectToAction(nameof(Index));
            }

            var hasher = new PasswordHasher<Kullanici>();
            kayit.SifreHash = hasher.HashPassword(kayit, yeniSifre);
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"\"{kayit.KullaniciAdi}\" kullanıcısının şifresi değiştirildi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
        public async Task<IActionResult> KullaniciSil(int id)
        {
            var kayit = await _db.Kullanicilar.FindAsync(id);
            if (kayit == null) return RedirectToAction(nameof(Index));

            // Kullanıcı kendi hesabını veya sistemdeki son (giriş yapılabilecek tek) aktif
            // kullanıcıyı silerse, programa bir daha kimse giriş yapamaz hale gelir.
            if (kayit.KullaniciAdi == User.Identity?.Name)
            {
                TempData["Hata"] = "Kendi hesabınızı silemezsiniz.";
                return RedirectToAction(nameof(Index));
            }
            if (kayit.Aktif && await _db.Kullanicilar.CountAsync(k => k.Aktif) <= 1)
            {
                TempData["Hata"] = "Son aktif kullanıcı silinemez; aksi halde sisteme kimse giriş yapamaz.";
                return RedirectToAction(nameof(Index));
            }
            if (kayit.Admin && await _db.Kullanicilar.CountAsync(k => k.Admin) <= 1)
            {
                TempData["Hata"] = "Son admin kullanıcı silinemez.";
                return RedirectToAction(nameof(Index));
            }

            _db.Kullanicilar.Remove(kayit);
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"\"{kayit.KullaniciAdi}\" kullanıcısı silindi.";
            return RedirectToAction(nameof(Index));
        }

        // ---- YEDEKLEME ----

        // Tüm dosyaları/satışları süreç aşamasına göre (Tüm Araç Havuzu, 1./2. Satış,
        // 6183/86 Tek Satış, Pazarlık Havuzu, Alıcıya Terk ve Farklar) ayrı sekmelerde,
        // her sekmede filtrelenebilir (AutoFilter) ve parasal sütunların altında
        // =TOPLA() formülleriyle toplanmış olarak tek bir "Master Veri Deposu" Excel
        // dosyası halinde indirir.
        public async Task<IActionResult> ExcelYedekIndir()
        {
            var dosyalar = await _db.Dosyalar.AsNoTracking().Include(d => d.Satislar).Include(d => d.IptalIade).ToListAsync();

            // Satışlardaki "Otopark Ücreti" sütunu, diğer ekranlarla (Alıcı Ödeme Bilgileri vb.)
            // aynı kademeli hesaplamayı göstersin diye tarife ve kategori sözlüğü yükleniyor.
            var genelAyar = await _db.GenelAyarlar.FirstOrDefaultAsync() ?? new GenelAyar();
            var otoparkKategoriSozlugu = await _db.AracCinsleri.ToDictionaryAsync(c => c.Ad, c => c.OtoparkKategorisi);

            using var wb = new XLWorkbook();

            // ---- 1) Tüm Araç Havuzu: her dosyanın özet durumu ----
            var wsHavuz = wb.Worksheets.Add("Tum_Arac_Havuzu");
            string[] havuzBaslik = { "Dosya No", "Plaka", "Adı Soyadı/Ünvanı", "Vergi Dairesi", "Muhammen Bedel", "Durum", "Aşama", "Kayıt Tarihi" };
            YaziBaslik(wsHavuz, havuzBaslik);
            int r = 2;
            foreach (var d in dosyalar.OrderBy(d => d.DosyaNo))
            {
                wsHavuz.Cell(r, 1).Value = d.DosyaNo;
                wsHavuz.Cell(r, 2).Value = d.Plaka;
                wsHavuz.Cell(r, 3).Value = d.AdiSoyadiUnvani;
                wsHavuz.Cell(r, 4).Value = d.VergiDairesiAdi;
                wsHavuz.Cell(r, 5).Value = d.MuhammenBedel;
                wsHavuz.Cell(r, 6).Value = d.DurumGorunenAd;
                wsHavuz.Cell(r, 7).Value = d.AsamaGorunen;
                wsHavuz.Cell(r, 8).Value = d.KayitTarihi;
                r++;
            }
            TabloyuTamamla(wsHavuz, r - 1, havuzBaslik.Length, new[] { 5 });

            // ---- 2-4) 1. Satış / 2. Satış / 6183-86 Tek Satış listeleri ----
            void SatisListesiYaz(IXLWorksheet ws, SatisTuru tur)
            {
                string[] baslik = { "Dosya No", "Plaka", "Satış Tarihi", "Sonuç", "Satış Bedeli", "Alıcı Adı Soyadı", "Alıcı TCKN/VKN", "Otopark Ücreti" };
                YaziBaslik(ws, baslik);
                int satir = 2;
                foreach (var d in dosyalar.OrderBy(d => d.DosyaNo))
                {
                    foreach (var s in d.Satislar.Where(s => s.SatisTuru == tur).OrderBy(s => s.Id))
                    {
                        ws.Cell(satir, 1).Value = d.DosyaNo;
                        ws.Cell(satir, 2).Value = d.Plaka;
                        ws.Cell(satir, 3).Value = s.SatisTarihi;
                        ws.Cell(satir, 4).Value = s.SonucGorunen;
                        ws.Cell(satir, 5).Value = s.SatisBedeli;
                        ws.Cell(satir, 6).Value = s.AliciAdiSoyadi;
                        ws.Cell(satir, 7).Value = s.AliciVKN ?? s.AliciTCKN;
                        ws.Cell(satir, 8).Value = OtoparkHesaplayici.GercekOtoparkUcreti(s, d.AracCinsi, otoparkKategoriSozlugu, genelAyar, d.CekiciVar, d.OtoparkKategorisiOverride);
                        satir++;
                    }
                }
                TabloyuTamamla(ws, satir - 1, baslik.Length, new[] { 5, 8 });
            }
            SatisListesiYaz(wb.Worksheets.Add("1_Satis_Listesi"), SatisTuru.BirinciSatis);
            SatisListesiYaz(wb.Worksheets.Add("2_Satis_Listesi"), SatisTuru.IkinciSatis);
            SatisListesiYaz(wb.Worksheets.Add("6183_86_Tek_Satis"), SatisTuru.Madde6183_86);

            // ---- 5) Pazarlık Havuzu: o ana kadar satılamamış, hâlâ pazarlık bekleyen dosyalar ----
            var wsPazarlik = wb.Worksheets.Add("Pazarlik_Havuzu");
            string[] pazarlikBaslik = { "Dosya No", "Plaka", "Adı Soyadı/Ünvanı", "Muhammen Bedel", "İlk Pazarlık Denemesi", "Vergi Dairesine İade Son Tarihi", "Deneme Sayısı" };
            YaziBaslik(wsPazarlik, pazarlikBaslik);
            r = 2;
            foreach (var d in dosyalar.Where(d => d.Asama == Dosya.SurecAsamasi.PazarlikBekliyor).OrderBy(d => d.DosyaNo))
            {
                var denemeler = d.Satislar.Where(s => s.SatisTuru == SatisTuru.Pazarlik).OrderBy(s => s.Id).ToList();
                wsPazarlik.Cell(r, 1).Value = d.DosyaNo;
                wsPazarlik.Cell(r, 2).Value = d.Plaka;
                wsPazarlik.Cell(r, 3).Value = d.AdiSoyadiUnvani;
                wsPazarlik.Cell(r, 4).Value = d.MuhammenBedel;
                wsPazarlik.Cell(r, 5).Value = denemeler.FirstOrDefault()?.SatisTarihi;
                wsPazarlik.Cell(r, 6).Value = d.PazarlikIadeSonTarihi;
                wsPazarlik.Cell(r, 7).Value = denemeler.Count;
                r++;
            }
            TabloyuTamamla(wsPazarlik, r - 1, pazarlikBaslik.Length, new[] { 4 });

            // ---- 6) Alıcıya Terk ve Farklar ----
            var wsTerk = wb.Worksheets.Add("Aliciya_Terk_ve_Farklar");
            string[] terkBaslik = { "Dosya No", "Plaka", "Durum", "Terk Edilen Alıcı", "Terk Edilen Kimlik No", "Terk Türü", "Terk Tutarı", "Terk Tarihi", "İki İhale Arası Fark - Kimden", "İki İhale Arası Fark Tutarı" };
            YaziBaslik(wsTerk, terkBaslik);
            r = 2;
            foreach (var d in dosyalar.Where(d => d.Durum == DosyaDurumu.AliciyaTerkEdildi || d.IkiIhaleArasiFark != null).OrderBy(d => d.DosyaNo))
            {
                var fark = d.IkiIhaleArasiFark;
                wsTerk.Cell(r, 1).Value = d.DosyaNo;
                wsTerk.Cell(r, 2).Value = d.Plaka;
                wsTerk.Cell(r, 3).Value = d.DurumGorunenAd;
                wsTerk.Cell(r, 4).Value = d.IptalIade?.TerkEdilenAdiSoyadi;
                wsTerk.Cell(r, 5).Value = d.IptalIade?.TerkEdilenKimlikNo;
                wsTerk.Cell(r, 6).Value = d.IptalIade?.TerkEdilenSatisTuru;
                wsTerk.Cell(r, 7).Value = d.IptalIade?.TerkTutari;
                wsTerk.Cell(r, 8).Value = d.IptalIade?.TerkTarihi;
                wsTerk.Cell(r, 9).Value = fark?.KimdenTahsilEdilecek;
                wsTerk.Cell(r, 10).Value = fark?.FarkTutari;
                r++;
            }
            TabloyuTamamla(wsTerk, r - 1, terkBaslik.Length, new[] { 7, 10 });

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            stream.Position = 0;
            var dosyaAdi = $"AracSatisYedek_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", dosyaAdi);
        }

        private static void YaziBaslik(IXLWorksheet ws, string[] basliklar)
        {
            for (int i = 0; i < basliklar.Length; i++) ws.Cell(1, i + 1).Value = basliklar[i];
            ExcelStilYardimcisi.BaslikSatiriniStille(ws, 1, basliklar.Length);
        }

        // Bir sekmeyi AutoFilter ile filtrelenebilir hale getirir, verilen (1 bazlı) parasal
        // sütunların altına =TOPLA() (SUM) formülü ekler ve sütun genişliklerini ayarlar.
        private static void TabloyuTamamla(IXLWorksheet ws, int sonVeriSatiri, int sutunSayisi, int[] paraSutunlari)
        {
            ExcelStilYardimcisi.VeriAlaniniStille(ws, 2, sonVeriSatiri, sutunSayisi);
            foreach (var sutun in paraSutunlari)
                ExcelStilYardimcisi.ParaSutunuBicimle(ws, sutun, 2, sonVeriSatiri);
            if (sonVeriSatiri >= 2)
            {
                ws.Range(1, 1, sonVeriSatiri, sutunSayisi).SetAutoFilter();
                var toplamSatiri = sonVeriSatiri + 1;
                ws.Cell(toplamSatiri, 1).Value = "TOPLAM";
                foreach (var sutun in paraSutunlari)
                {
                    var hucre = ws.Cell(toplamSatiri, sutun);
                    hucre.FormulaA1 = $"=SUM({ws.Cell(2, sutun).Address}:{ws.Cell(sonVeriSatiri, sutun).Address})";
                    hucre.Style.NumberFormat.Format = "#,##0.00";
                }
                ExcelStilYardimcisi.ToplamSatiriniStille(ws, toplamSatiri, sutunSayisi);
            }
            ExcelStilYardimcisi.SayfayiHazirla(ws);
        }

        // Ham SQLite veritabanı dosyasının (.db) doğrudan indirilmesi - fiziksel yedek olarak kullanılabilir.
        public IActionResult VeritabaniYedekIndir()
        {
            var dbYolu = Path.Combine(Directory.GetCurrentDirectory(), "AracSatis.db");
            if (!System.IO.File.Exists(dbYolu))
            {
                TempData["Hata"] = "Veritabanı dosyası bulunamadı.";
                return RedirectToAction(nameof(Index));
            }
            var bytes = System.IO.File.ReadAllBytes(dbYolu);
            var dosyaAdi = $"AracSatis_Yedek_{DateTime.Now:yyyyMMdd_HHmmss}.db";
            return File(bytes, "application/octet-stream", dosyaAdi);
        }

        // ---- ACCESS (.accdb) YEDEK OLUŞTURMA ----
        // NOT: Bu özellik yalnızca Windows'ta ve bilgisayarda "Microsoft Access Database Engine"
        // (ücretsiz Microsoft dağıtımı) veya Microsoft Access kurulu olduğunda çalışır, çünkü
        // .accdb formatı Microsoft'un ACE OLEDB sürücüsünü gerektirir. Kurulu değilse aşağıda
        // anlaşılır bir hata mesajı gösterilir ve Excel yedek alternatif olarak önerilir.
        public async Task<IActionResult> AccessYedekOlustur()
        {
            if (!OperatingSystem.IsWindows())
            {
                TempData["Hata"] = "Access (.accdb) dosyası oluşturma özelliği yalnızca Windows üzerinde çalışır. " +
                    "Bunun yerine 'Excel Yedek İndir' seçeneğini kullanıp indirilen dosyayı Access'te " +
                    "Dış Veri Al > Excel yoluyla içe aktarabilirsiniz.";
                return RedirectToAction(nameof(Index));
            }

            var klasor = Path.Combine(Directory.GetCurrentDirectory(), "Backups");
            Directory.CreateDirectory(klasor);
            var accdbYolu = Path.Combine(klasor, $"AracSatisAccessYedek_{DateTime.Now:yyyyMMdd_HHmmss}.accdb");

            try
            {
                AccdbOlustur(accdbYolu);
                var dosyalar = await _db.Dosyalar.AsNoTracking().ToListAsync();
                var satislar = await _db.Satislar.AsNoTracking().Include(s => s.Dosya).ToListAsync();
                var iptalIadeler = await _db.IptalIadeler.AsNoTracking().Include(i => i.Dosya).ToListAsync();
                var genelAyar = await _db.GenelAyarlar.FirstOrDefaultAsync() ?? new GenelAyar();
                var otoparkKategoriSozlugu = await _db.AracCinsleri.ToDictionaryAsync(c => c.Ad, c => c.OtoparkKategorisi);
                var resmiTatiller = await _db.ResmiTatiller.Select(t => t.Tarih.Date).ToListAsync();
                AccdbTablolariniDoldur(accdbYolu, dosyalar, satislar, iptalIadeler, genelAyar, otoparkKategoriSozlugu, resmiTatiller);
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Access (.accdb) dosyası oluşturulamadı: " + ex.Message +
                    " Bilgisayarınızda 'Microsoft Access Database Engine 2016 Redistributable' " +
                    "(veya Microsoft Access) kurulu olduğundan emin olun. Alternatif olarak " +
                    "'Excel Yedek İndir' seçeneğini kullanabilirsiniz.";
                return RedirectToAction(nameof(Index));
            }

            var bytes = System.IO.File.ReadAllBytes(accdbYolu);
            return File(bytes, "application/msaccess", Path.GetFileName(accdbYolu));
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static void AccdbOlustur(string yol)
        {
            // ADOX (Microsoft ADO Ext. for DDL and Security) COM bileşeni üzerinden,
            // derleme zamanında COM referansına ihtiyaç duymadan (late-binding) boş bir
            // .accdb veritabanı dosyası oluşturulur.
            var catalogType = Type.GetTypeFromProgID("ADOX.Catalog")
                ?? throw new InvalidOperationException("ADOX bileşeni bulunamadı.");
            dynamic catalog = Activator.CreateInstance(catalogType)!;
            try
            {
                string baglantiDizesi = $"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={yol};";
                catalog.Create(baglantiDizesi);
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(catalog);
            }
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static void AccdbTablolariniDoldur(string yol, List<Dosya> dosyalar, List<Satis> satislar, List<IptalIade> iptalIadeler,
            GenelAyar genelAyar, Dictionary<string, OtoparkAracKategorisi> otoparkKategoriSozlugu, List<DateTime> resmiTatiller)
        {
            string baglantiDizesi = $"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={yol};";
            using var conn = new System.Data.OleDb.OleDbConnection(baglantiDizesi);
            conn.Open();

            void Calistir(string sql)
            {
                using var cmd = new System.Data.OleDb.OleDbCommand(sql, conn);
                cmd.ExecuteNonQuery();
            }

            Calistir(@"CREATE TABLE Dosyalar (
                DosyaNo TEXT(20), KayitTarihi DATETIME, VergiDairesi TEXT(150), AlacakliVD TEXT(150),
                TCKN TEXT(11), VKN TEXT(10), AdiSoyadi TEXT(150), Plaka TEXT(15), Marka TEXT(60),
                Cins TEXT(60), ModelYili INTEGER, MuhammenBedel CURRENCY, Teminat CURRENCY,
                DamgaVergisi CURRENCY, Durum TEXT(30))");

            Calistir(@"CREATE TABLE Satislar (
                DosyaNo TEXT(20), SatisTuru TEXT(30), SatisTarihi DATETIME, Sonuc TEXT(30),
                SatisBedeli CURRENCY, Alici TEXT(150), Vade DATETIME, OtoparkUcreti CURRENCY)");

            Calistir(@"CREATE TABLE IptalIadeKapama (
                DosyaNo TEXT(20), SatisIptali TEXT(10), IptalNedeni MEMO,
                SatisIadesi TEXT(10), IadeNedeni MEMO, DosyaKapatildi TEXT(10))");

            foreach (var d in dosyalar)
            {
                using var cmd = new System.Data.OleDb.OleDbCommand(
                    "INSERT INTO Dosyalar (DosyaNo, KayitTarihi, VergiDairesi, AlacakliVD, TCKN, VKN, AdiSoyadi, Plaka, Marka, Cins, ModelYili, MuhammenBedel, Teminat, DamgaVergisi, Durum) " +
                    "VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)", conn);
                cmd.Parameters.AddWithValue("?", d.DosyaNo);
                cmd.Parameters.AddWithValue("?", d.KayitTarihi);
                cmd.Parameters.AddWithValue("?", d.VergiDairesiAdi);
                cmd.Parameters.AddWithValue("?", d.AlacakliVergiDairesi);
                cmd.Parameters.AddWithValue("?", (object?)d.TCKimlikNumarasi ?? DBNull.Value);
                cmd.Parameters.AddWithValue("?", (object?)d.VergiKimlikNumarasi ?? DBNull.Value);
                cmd.Parameters.AddWithValue("?", d.AdiSoyadiUnvani);
                cmd.Parameters.AddWithValue("?", d.Plaka);
                cmd.Parameters.AddWithValue("?", d.AracMarkasi);
                cmd.Parameters.AddWithValue("?", d.AracCinsi);
                cmd.Parameters.AddWithValue("?", d.ModelYili);
                cmd.Parameters.AddWithValue("?", d.MuhammenBedel);
                cmd.Parameters.AddWithValue("?", d.Teminat);
                cmd.Parameters.AddWithValue("?", d.DamgaVergisiTutari);
                cmd.Parameters.AddWithValue("?", d.Durum.ToString());
                cmd.ExecuteNonQuery();
            }

            foreach (var s in satislar)
            {
                using var cmd = new System.Data.OleDb.OleDbCommand(
                    "INSERT INTO Satislar (DosyaNo, SatisTuru, SatisTarihi, Sonuc, SatisBedeli, Alici, Vade, OtoparkUcreti) " +
                    "VALUES (?,?,?,?,?,?,?,?)", conn);
                cmd.Parameters.AddWithValue("?", s.Dosya?.DosyaNo ?? "");
                cmd.Parameters.AddWithValue("?", s.SatisTuru.ToString());
                cmd.Parameters.AddWithValue("?", s.SatisTarihi);
                cmd.Parameters.AddWithValue("?", s.SatisSonucu.ToString());
                cmd.Parameters.AddWithValue("?", (object?)s.SatisBedeli ?? DBNull.Value);
                cmd.Parameters.AddWithValue("?", (object?)s.AliciAdiSoyadi ?? "");
                cmd.Parameters.AddWithValue("?", IhaleTarihHesaplayici.SatisVadeTarihi(s, resmiTatiller));
                cmd.Parameters.AddWithValue("?", OtoparkHesaplayici.GercekOtoparkUcreti(s, s.Dosya?.AracCinsi, otoparkKategoriSozlugu, genelAyar, s.Dosya?.CekiciVar ?? false, s.Dosya?.OtoparkKategorisiOverride));
                cmd.ExecuteNonQuery();
            }

            foreach (var x in iptalIadeler)
            {
                using var cmd = new System.Data.OleDb.OleDbCommand(
                    "INSERT INTO IptalIadeKapama (DosyaNo, SatisIptali, IptalNedeni, SatisIadesi, IadeNedeni, DosyaKapatildi) " +
                    "VALUES (?,?,?,?,?,?)", conn);
                cmd.Parameters.AddWithValue("?", x.Dosya?.DosyaNo ?? "");
                cmd.Parameters.AddWithValue("?", x.SatisIptaliSecildi ? "Evet" : "Hayır");
                cmd.Parameters.AddWithValue("?", (object?)x.IptalNedeni ?? "");
                cmd.Parameters.AddWithValue("?", x.SatisIadesiSecildi ? "Evet" : "Hayır");
                cmd.Parameters.AddWithValue("?", (object?)x.IadeNedeni ?? "");
                cmd.Parameters.AddWithValue("?", x.DosyaKapatildi ? "Evet" : "Hayır");
                cmd.ExecuteNonQuery();
            }
        }
    }
}
