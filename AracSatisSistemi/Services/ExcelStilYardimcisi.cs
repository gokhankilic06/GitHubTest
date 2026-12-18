using ClosedXML.Excel;

namespace AracSatisSistemi.Services
{
    // Tüm Excel çıktılarında (TutanakRapor/Dosya/Listeler/Pazarlık/Satış/SatışTakvimi/TümDetay)
    // aynı görünümü sağlamak için ortak biçimlendirme: kalın+gri dolgulu başlık satırı,
    // tüm hücrelerde ince kenarlık, para sütunlarında binlik ayraçlı sayı biçimi, donmuş
    // başlık satırı ve A4 yatay sayfaya sığdırma. Daha önce yalnızca İstatistik ekranının
    // Excel çıktılarında uygulanan stil, burada tek yerden tüm ekranlara yayılır.
    public static class ExcelStilYardimcisi
    {
        private static readonly XLColor BaslikDolgu = XLColor.FromArgb(0xe9, 0xec, 0xef);

        // baslikSatirSayisi: başlık kaç satır sürüyorsa (çoğu ekranda 1) - donma ve
        // kenarlık/aralık hesaplarında kullanılır.
        public static void BaslikSatiriniStille(IXLWorksheet ws, int satirNo, int sutunSayisi)
        {
            var alan = ws.Range(satirNo, 1, satirNo, sutunSayisi);
            alan.Style.Font.Bold = true;
            alan.Style.Fill.BackgroundColor = BaslikDolgu;
            alan.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            alan.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            alan.Style.Alignment.WrapText = true;
            alan.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            alan.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        }

        public static void VeriAlaniniStille(IXLWorksheet ws, int ilkSatir, int sonSatir, int sutunSayisi)
        {
            if (sonSatir < ilkSatir) return;
            var alan = ws.Range(ilkSatir, 1, sonSatir, sutunSayisi);
            alan.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            alan.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        }

        public static void ParaSutunuBicimle(IXLWorksheet ws, int sutun, int ilkSatir, int sonSatir)
        {
            if (sonSatir < ilkSatir) return;
            ws.Range(ilkSatir, sutun, sonSatir, sutun).Style.NumberFormat.Format = "#,##0.00";
        }

        public static void ToplamSatiriniStille(IXLWorksheet ws, int satirNo, int sutunSayisi)
        {
            var alan = ws.Range(satirNo, 1, satirNo, sutunSayisi);
            alan.Style.Font.Bold = true;
            alan.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            alan.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        }

        // Sayfayı A4'e sığdırır (çok sütunlu listelerde yatay), başlık satırını dondurur ve
        // sütun genişliklerini içeriğe göre ayarlar - Yazdır/PDF çıktısıyla tutarlı görünüm için.
        public static void SayfayiHazirla(IXLWorksheet ws, int donacakSatirSayisi = 1, bool yatay = true)
        {
            ws.Columns().AdjustToContents();
            ws.SheetView.FreezeRows(donacakSatirSayisi);
            ws.PageSetup.PageOrientation = yatay ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.FitToPages(1, 0);
            ws.PageSetup.Margins.SetLeft(0.3).SetRight(0.3).SetTop(0.5).SetBottom(0.5);
        }
    }
}
