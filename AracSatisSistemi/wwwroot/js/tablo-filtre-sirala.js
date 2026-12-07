// Excel benzeri tablo filtresi/sıralaması: verilen bir <table>'ın her sütun başlığına
// küçük bir ok butonu ekler; bu butona tıklanınca o sütundaki benzersiz değerlerin
// onay kutulu listesi (arama kutusuyla birlikte) ve "A'dan Z'ye/Z'den A'ya Sırala"
// seçenekleri açılır - tıpkı Excel'in AutoFilter'ı gibi. Sayısal/tarih sütunlarında
// doğru sıralama için ilgili <td>'ye data-sort="<ham deger>" eklenmelidir (yoksa hücre
// metni kullanılır).
function tabloFiltreSiralaKur(tabloSecici, haricSutunlar) {
    const tablo = document.querySelector(tabloSecici);
    if (!tablo) return;
    const thead = tablo.querySelector('thead');
    const tbody = tablo.querySelector('tbody');
    if (!thead || !tbody) return;
    haricSutunlar = haricSutunlar || [];

    const basliklar = Array.from(thead.querySelectorAll('th'));
    // Her sütun için aktif filtre: null = filtre yok (hepsi görünür), Set = sadece bu
    // değerlere sahip satırlar görünür.
    const aktifFiltreler = new Map();
    let aktifMenu = null;

    function satirHucreDegeri(satir, sutunIndex) {
        const hucre = satir.children[sutunIndex];
        if (!hucre) return '';
        return hucre.textContent.trim();
    }
    function satirHucreSiralamaDegeri(satir, sutunIndex) {
        const hucre = satir.children[sutunIndex];
        if (!hucre) return '';
        return hucre.dataset.sort !== undefined ? hucre.dataset.sort : hucre.textContent.trim();
    }

    function orijinalSatirlar() {
        return Array.from(tbody.querySelectorAll('tr')).filter(tr => !tr.classList.contains('tutanak-bos-satir'));
    }

    function filtreleriUygula() {
        const satirlar = orijinalSatirlar();
        satirlar.forEach(satir => {
            let gorunur = true;
            aktifFiltreler.forEach((secili, sutunIndex) => {
                if (secili === null) return;
                const deger = satirHucreDegeri(satir, sutunIndex);
                if (!secili.has(deger)) gorunur = false;
            });
            satir.style.display = gorunur ? '' : 'none';
        });
        // Hic satir gorunmuyorsa bilgilendirici bir satir goster/gizle
        let bosSatir = tbody.querySelector('.tutanak-bos-satir');
        const hicGorunurYok = satirlar.every(s => s.style.display === 'none');
        if (hicGorunurYok) {
            if (!bosSatir) {
                bosSatir = document.createElement('tr');
                bosSatir.className = 'tutanak-bos-satir';
                const td = document.createElement('td');
                td.colSpan = basliklar.length;
                td.className = 'text-center text-muted';
                td.textContent = 'Filtreye uyan kayıt bulunamadı.';
                bosSatir.appendChild(td);
                tbody.appendChild(bosSatir);
            }
            bosSatir.style.display = '';
        } else if (bosSatir) {
            bosSatir.style.display = 'none';
        }
        basliklar.forEach((th, i) => {
            const buton = th.querySelector('.tutanak-filtre-btn');
            if (!buton) return;
            const aktif = aktifFiltreler.get(i);
            buton.classList.toggle('tutanak-filtre-aktif', !!aktif);
        });
    }

    function sirala(sutunIndex, yon) {
        const satirlar = orijinalSatirlar();
        // parseFloat "2026-12-06" gibi bir ISO tarih metninden de (yalnızca "2026" kısmını
        // okuyarak) sessizce bir sayı üretir; bu yüzden "sayısal mı" kontrolü METNİN
        // TAMAMININ sayı olup olmadığını (regex ile) denetler - aksi halde tarih sütunları
        // (data-sort="yyyy-MM-dd") yanlışlıkla sayısal gibi (ve eksik duyarlılıkla) sıralanır.
        const sayiRegex = /^-?\d+([.,]\d+)?$/;
        const sayisalMi = satirlar.length > 0 && satirlar.every(s => {
            const d = satirHucreSiralamaDegeri(s, sutunIndex).toString().trim();
            return d === '' || sayiRegex.test(d);
        }) && satirlar.some(s => satirHucreSiralamaDegeri(s, sutunIndex) !== '');

        satirlar.sort((a, b) => {
            let da = satirHucreSiralamaDegeri(a, sutunIndex);
            let db = satirHucreSiralamaDegeri(b, sutunIndex);
            let sonuc;
            if (sayisalMi) {
                const na = da === '' ? -Infinity : parseFloat(da.toString().replace(',', '.'));
                const nb = db === '' ? -Infinity : parseFloat(db.toString().replace(',', '.'));
                sonuc = na - nb;
            } else {
                sonuc = da.toString().localeCompare(db.toString(), 'tr-TR', { numeric: true, sensitivity: 'base' });
            }
            return yon === 'desc' ? -sonuc : sonuc;
        });
        satirlar.forEach(s => tbody.appendChild(s));
        const bosSatir = tbody.querySelector('.tutanak-bos-satir');
        if (bosSatir) tbody.appendChild(bosSatir);

        basliklar.forEach((th, i) => {
            const ok = th.querySelector('.tutanak-sirala-ok');
            if (ok) ok.textContent = i === sutunIndex ? (yon === 'asc' ? '▲' : '▼') : '';
        });
    }

    function menuyuKapat() {
        if (aktifMenu) { aktifMenu.remove(); aktifMenu = null; }
    }
    document.addEventListener('click', e => {
        if (aktifMenu && !aktifMenu.contains(e.target) && !e.target.closest('.tutanak-filtre-btn')) menuyuKapat();
    });

    function menuAc(th, sutunIndex) {
        if (aktifMenu) { menuyuKapat(); return; }
        const satirlar = orijinalSatirlar();
        const tumDegerler = [...new Set(satirlar.map(s => satirHucreDegeri(s, sutunIndex)))].sort((a, b) => a.localeCompare(b, 'tr-TR', { numeric: true }));
        const mevcutSecili = aktifFiltreler.get(sutunIndex) || new Set(tumDegerler);

        const menu = document.createElement('div');
        menu.className = 'tutanak-filtre-menu';
        menu.innerHTML = `
            <div class="tutanak-filtre-sirala-secenek" data-yon="asc">▲ A'dan Z'ye Sırala</div>
            <div class="tutanak-filtre-sirala-secenek" data-yon="desc">▼ Z'den A'ya Sırala</div>
            <hr class="my-1" />
            <input type="text" class="form-control form-control-sm tutanak-filtre-arama" placeholder="Ara..." />
            <div class="tutanak-filtre-liste"></div>
            <hr class="my-1" />
            <div class="d-flex justify-content-between gap-1">
                <button type="button" class="btn btn-sm btn-link p-0 tutanak-filtre-tumu">Tümünü Seç</button>
                <button type="button" class="btn btn-sm btn-link p-0 tutanak-filtre-hicbiri">Tümünü Kaldır</button>
            </div>
            <div class="d-flex justify-content-end gap-2 mt-2">
                <button type="button" class="btn btn-sm btn-outline-secondary tutanak-filtre-iptal">Vazgeç</button>
                <button type="button" class="btn btn-sm btn-primary tutanak-filtre-uygula">Uygula</button>
            </div>
        `;
        const liste = menu.querySelector('.tutanak-filtre-liste');
        function listeyiCiz(filtreMetni) {
            liste.innerHTML = '';
            const terim = (filtreMetni || '').toLocaleLowerCase('tr-TR');
            tumDegerler.filter(d => d.toLocaleLowerCase('tr-TR').includes(terim)).forEach(deger => {
                const id = 'tf_' + sutunIndex + '_' + Math.random().toString(36).slice(2);
                const satir = document.createElement('div');
                satir.className = 'form-check';
                satir.innerHTML = `<input class="form-check-input" type="checkbox" id="${id}" ${mevcutSecili.has(deger) ? 'checked' : ''}><label class="form-check-label" for="${id}">${deger || '(boş)'}</label>`;
                satir.querySelector('input').addEventListener('change', e => {
                    if (e.target.checked) mevcutSecili.add(deger); else mevcutSecili.delete(deger);
                });
                liste.appendChild(satir);
            });
        }
        listeyiCiz('');

        menu.querySelector('.tutanak-filtre-arama').addEventListener('input', e => listeyiCiz(e.target.value));
        menu.querySelector('.tutanak-filtre-tumu').addEventListener('click', () => { tumDegerler.forEach(d => mevcutSecili.add(d)); listeyiCiz(menu.querySelector('.tutanak-filtre-arama').value); });
        menu.querySelector('.tutanak-filtre-hicbiri').addEventListener('click', () => { mevcutSecili.clear(); listeyiCiz(menu.querySelector('.tutanak-filtre-arama').value); });
        menu.querySelectorAll('.tutanak-filtre-sirala-secenek').forEach(el => {
            el.addEventListener('click', () => { sirala(sutunIndex, el.dataset.yon); menuyuKapat(); });
        });
        menu.querySelector('.tutanak-filtre-iptal').addEventListener('click', menuyuKapat);
        menu.querySelector('.tutanak-filtre-uygula').addEventListener('click', () => {
            aktifFiltreler.set(sutunIndex, mevcutSecili.size === tumDegerler.length ? null : new Set(mevcutSecili));
            filtreleriUygula();
            menuyuKapat();
        });

        th.style.position = 'relative';
        th.appendChild(menu);
        aktifMenu = menu;
    }

    basliklar.forEach((th, i) => {
        if (haricSutunlar.includes(i)) return;
        const mevcutMetin = th.textContent.trim();
        th.textContent = '';
        th.classList.add('tutanak-th');

        const etiket = document.createElement('span');
        etiket.className = 'tutanak-th-label';
        etiket.textContent = mevcutMetin + ' ';
        th.appendChild(etiket);

        const ok = document.createElement('span');
        ok.className = 'tutanak-sirala-ok';
        th.appendChild(ok);

        const buton = document.createElement('button');
        buton.type = 'button';
        buton.className = 'tutanak-filtre-btn no-print';
        buton.innerHTML = '<i class="bi bi-caret-down-fill"></i>';
        buton.addEventListener('click', ev => { ev.stopPropagation(); menuAc(th, i); });
        th.appendChild(buton);
    });
}
