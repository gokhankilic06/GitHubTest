// Ortak PDF/Yazdırma yardımcı fonksiyonu.
// Önceden her sayfa kendi içinde tüm alanı TEK bir resme sıkıştırıp sayfaya yapıştırıyordu;
// içerik bir A4 sayfasından uzun olduğunda bu resim orantılı olarak çok büyüyüp sayfa
// sınırının dışına taşıyordu (çıktı "çok büyük" görünüyordu), kısa içerikte ise sayfanın
// büyük kısmı boş kalıyordu. Bu fonksiyon alanı tek bir canvas'a yakalayıp, gerekirse
// birden fazla A4 sayfasına bölerek ekler; böylece her sayfa gerçek ölçeğinde kalır.
function alanDanPdfOlustur(alan, pdf, secenekler) {
    secenekler = secenekler || {};
    const kenarBosluk = secenekler.kenarBosluk ?? 10;
    // Resmi, tek sayfalık olması gereken belgelerde (ör. Araç Satış Kararı) kullanılır:
    // içerik bir A4 sayfasından biraz uzun olsa bile (uzun unvan/adres satırları gibi
    // değişken, önceden kestirilemeyen nedenlerle) ikinci sayfaya taşmaz, oranı bozulmadan
    // küçültülüp tek sayfaya sığdırılır. Varsayılan (false) davranış - uzun listelerin
    // (ör. Satış Listesi, İhale Tutanağı toplu dökümü) birden fazla sayfaya gerçek
    // ölçeğinde bölünmesi - hiçbir çağıran için değişmez.
    const tekSayfayaSigdir = secenekler.tekSayfayaSigdir ?? false;
    const sayfaGenislikMm = pdf.internal.pageSize.getWidth();
    const sayfaYukseklikMm = pdf.internal.pageSize.getHeight();
    const genislik = sayfaGenislikMm - (2 * kenarBosluk);
    const kullanilabilirYukseklikMm = sayfaYukseklikMm - (2 * kenarBosluk);

    // Ekrandaki "sayfa" alanının (.a4-sayfa/.yatay-sayfa vb.) kendi çerçeve çizgisi
    // (border: 1px solid ...), sadece gerçek tarayıcı yazdırmasında (@media print)
    // kaldırılıyordu - ama bu fonksiyon html2canvas ile ekranı OLDUĞU GİBİ görüntü
    // olarak yakaladığından (gerçek bir yazdırma değil), o kural hiç devreye girmeden
    // çerçeve PDF'e/çıktıya da çiziliyordu. Yakalamadan hemen önce dıştaki çerçeveyi
    // geçici olarak kaldırıp sonra geri koyarak, tüm çıktılarda (hangi sayfadan
    // alınırsa alınsın) bu istenmeyen dikdörtgen kaldırılmış olur - tablo hücrelerinin
    // kendi çizgileri gibi asıl içeriğe ait çizgiler buna dahil değil, dokunulmuyor.
    const eskiCerceve = alan.style.border;
    alan.style.border = 'none';

    return html2canvas(alan, { scale: 2 }).then(canvas => {
        alan.style.border = eskiCerceve;
        const pxPerMm = canvas.width / genislik;
        const sayfaYukseklikPx = Math.floor(kullanilabilirYukseklikMm * pxPerMm);

        if (canvas.height <= sayfaYukseklikPx) {
            const yukseklik = canvas.height / pxPerMm;
            pdf.addImage(canvas.toDataURL('image/png'), 'PNG', kenarBosluk, kenarBosluk, genislik, yukseklik);
            return pdf;
        }

        if (tekSayfayaSigdir) {
            const yukseklikMm = canvas.height / pxPerMm;
            const olcek = kullanilabilirYukseklikMm / yukseklikMm;
            const sigdirilmisGenislik = genislik * olcek;
            const xOffset = kenarBosluk + (genislik - sigdirilmisGenislik) / 2;
            pdf.addImage(canvas.toDataURL('image/png'), 'PNG', xOffset, kenarBosluk, sigdirilmisGenislik, kullanilabilirYukseklikMm);
            return pdf;
        }

        let kalan = canvas.height;
        let offset = 0;
        let ilkParca = true;
        while (kalan > 0) {
            const buParcaPx = Math.min(sayfaYukseklikPx, kalan);
            const parca = document.createElement('canvas');
            parca.width = canvas.width;
            parca.height = buParcaPx;
            parca.getContext('2d').drawImage(
                canvas, 0, offset, canvas.width, buParcaPx,
                0, 0, canvas.width, buParcaPx
            );

            if (!ilkParca) pdf.addPage();
            const yukseklikMm = buParcaPx / pxPerMm;
            pdf.addImage(parca.toDataURL('image/png'), 'PNG', kenarBosluk, kenarBosluk, genislik, yukseklikMm);

            offset += buParcaPx;
            kalan -= buParcaPx;
            ilkParca = false;
        }
        return pdf;
    }).catch(hata => {
        alan.style.border = eskiCerceve;
        throw hata;
    });
}
