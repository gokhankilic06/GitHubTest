using Microsoft.EntityFrameworkCore;
using AracSatisSistemi.Models;

namespace AracSatisSistemi.Data
{
    public class AppDbContext : DbContext
    {
        // Denetim izi (audit log) için: kaydetmeden önce tespit edilen alan değişiklikleri
        // (bkz. DegisiklikleriTopla) bu isteğe özel tampona yazılır, IslemKaydiFiltresi de
        // isteğin sonunda okur. Testler/araçlar DbContext'i tamponsuz da kurabilsin diye
        // opsiyonel (null olabilir).
        private readonly DegisiklikTamponu? _degisiklikTamponu;

        public AppDbContext(DbContextOptions<AppDbContext> options, DegisiklikTamponu? degisiklikTamponu = null) : base(options)
        {
            _degisiklikTamponu = degisiklikTamponu;
        }

        public DbSet<Dosya> Dosyalar => Set<Dosya>();
        public DbSet<Satis> Satislar => Set<Satis>();
        public DbSet<IptalIade> IptalIadeler => Set<IptalIade>();

        public DbSet<AracMarkasi> AracMarkalari => Set<AracMarkasi>();
        public DbSet<AracModeli> AracModelleri => Set<AracModeli>();
        public DbSet<AracCinsi> AracCinsleri => Set<AracCinsi>();
        public DbSet<VergiDairesiKaydi> VergiDaireleri => Set<VergiDairesiKaydi>();
        public DbSet<OtoparkKaydi> Otoparklar => Set<OtoparkKaydi>();
        public DbSet<AracRengi> AracRenkleri => Set<AracRengi>();

        public DbSet<KomisyonAyari> KomisyonAyarlari => Set<KomisyonAyari>();
        public DbSet<GenelAyar> GenelAyarlar => Set<GenelAyar>();
        public DbSet<ResmiTatil> ResmiTatiller => Set<ResmiTatil>();
        public DbSet<AliciKaydi> AliciKayitlari => Set<AliciKaydi>();
        public DbSet<KomisyonOturumu> KomisyonOturumlari => Set<KomisyonOturumu>();
        public DbSet<KomisyonOturumuDosya> KomisyonOturumuDosyalari => Set<KomisyonOturumuDosya>();
        public DbSet<SatisTarihi> SatisTarihleri => Set<SatisTarihi>();
        public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
        public DbSet<GirisKaydi> GirisKayitlari => Set<GirisKaydi>();
        public DbSet<IslemKaydi> IslemKayitlari => Set<IslemKaydi>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Dosya>()
                .HasIndex(d => d.DosyaNo)
                .IsUnique();

            modelBuilder.Entity<Dosya>()
                .HasMany(d => d.Satislar)
                .WithOne(s => s.Dosya!)
                .HasForeignKey(s => s.DosyaId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Dosya>()
                .HasOne(d => d.IptalIade)
                .WithOne(i => i.Dosya!)
                .HasForeignKey<IptalIade>(i => i.DosyaId)
                .OnDelete(DeleteBehavior.Cascade);

            // Silinen (Durum = Silindi) dosyalar veritabanından tamamen kaldırılmaz (bkz.
            // DosyaController.Sil) - bu global sorgu filtresi sayesinde her yerde (listeler,
            // istatistikler, dosya no üretimi dahil varsayılan _db.Dosyalar sorguları)
            // otomatik olarak görünmez olurlar; yalnızca Tüm Detay (TumDetayController) ve
            // dosya no üretimi (SeedData.YeniDosyaNoUret) bilerek IgnoreQueryFilters() ile
            // bu filtreyi aşıp silinenleri de görür/sayar.
            modelBuilder.Entity<Dosya>()
                .HasQueryFilter(d => d.Durum != DosyaDurumu.Silindi);

            modelBuilder.Entity<AliciKaydi>()
                .HasIndex(a => a.VergiNumarasi)
                .IsUnique();

            modelBuilder.Entity<SatisTarihi>()
                .HasIndex(s => s.Tarih)
                .IsUnique();

            modelBuilder.Entity<Kullanici>()
                .HasIndex(k => k.KullaniciAdi)
                .IsUnique();
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            DegisiklikleriTopla();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            DegisiklikleriTopla();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        // Denetim izinde ham değerleri göstermenin KVKK açısından sakıncalı olacağı alanlar
        // (TCKN/VKN/şifre hash'i vb.) - bunlarda değişikliğin OLDUĞU belirtilir, değerler değil.
        private static readonly HashSet<string> HassasAlanlar = new(StringComparer.OrdinalIgnoreCase)
        {
            "TCKimlikNumarasi", "VergiKimlikNumarasi", "AliciTCKN", "AliciVKN", "SifreHash", "TerkEdilenKimlikNo"
        };

        // Kendi kaydı kendini loglayan sonsuz gürültüyü önlemek için denetim tablolarının
        // kendi değişiklikleri bu mekanizmaya dahil edilmez.
        private static readonly HashSet<Type> Izlenmeyenler = new() { typeof(IslemKaydi), typeof(GirisKaydi) };

        private void DegisiklikleriTopla()
        {
            if (_degisiklikTamponu == null) return;

            ChangeTracker.DetectChanges();
            foreach (var entry in ChangeTracker.Entries())
            {
                if (Izlenmeyenler.Contains(entry.Entity.GetType())) continue;
                var adi = entry.Entity.GetType().Name;

                if (entry.State == EntityState.Added)
                {
                    _degisiklikTamponu.Degisiklikler.Add($"Yeni {adi} kaydı eklendi");
                }
                else if (entry.State == EntityState.Deleted)
                {
                    _degisiklikTamponu.Degisiklikler.Add($"{adi} kaydı silindi");
                }
                else if (entry.State == EntityState.Modified)
                {
                    foreach (var prop in entry.Properties)
                    {
                        if (!prop.IsModified || prop.Metadata.Name == "Id") continue;
                        var alanAdi = prop.Metadata.Name;
                        var gizliMi = HassasAlanlar.Contains(alanAdi);
                        var eski = gizliMi ? "(gizli)" : prop.OriginalValue?.ToString() ?? "-";
                        var yeni = gizliMi ? "(gizli)" : prop.CurrentValue?.ToString() ?? "-";
                        if (!gizliMi && eski == yeni) continue;
                        _degisiklikTamponu.Degisiklikler.Add($"{adi}.{alanAdi}: '{eski}' → '{yeni}'");
                    }
                }
            }
        }
    }
}
