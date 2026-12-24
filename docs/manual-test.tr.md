# Aşama 3 manuel test listesi

Demo hesaplar: `owner@`, `admin@`, `mert@`, `selin@flowdesk.test`. Parola `.env` dosyasındaki `DEMO_PASSWORD` değeridir.

## Genel
- [ ] Kendi hesabınla giriş yapınca eski workspace'lerin ve üyelerin duruyor.
- [ ] Sol menüde Müşteriler, Projeler, Görevlerim, Üyeler, Ayarlar (yalnızca Owner) ve Hesap var.
- [ ] Dil düğmesi tüm arayüzü değiştiriyor ve sayfa yenilenince hatırlanıyor.
- [ ] Koyu ve açık tema ile dar ekran görünümü düzgün.

## Müşteriler (owner ile)
- [ ] Yeni müşteri ekle; boş ad ve hatalı e-posta uyarı veriyor.
- [ ] "yesil" araması "Yeşil Vadi Tarım" müşterisini buluyor.
- [ ] Durum filtresi, ada ve tarihe göre sıralama çalışıyor.
- [ ] Projesi olan müşteride Sil kapalı, Arşivle açık.
- [ ] Arşivlenen müşteri "Arşivlenenleri göster" ile bulunuyor ve geri yüklenebiliyor.

## Projeler
- [ ] Kart ve liste görünümü arasında geçiş yap; arama ve filtreleri dene.
- [ ] Yeni proje oluştur, müşteri ve ekip seç.
- [ ] Bitiş tarihi başlangıçtan önceyse kaydedilmiyor.
- [ ] İlerleme yüzdesi, bir görevi Tamamlandı'ya taşıyınca artıyor.

## Görevler ve pano
- [ ] Görev oluştur; atama, tarih, öncelik ve etiket ver.
- [ ] Kartı başka sütuna sürükle, aynı sütunda sırasını değiştir, sayfayı yenile: yeri aynı.
- [ ] Karttaki taşıma düğmesiyle, yalnızca klavye kullanarak taşı.
- [ ] Karta tıkla: detay paneli açılıyor; düzenle, yorum ekle, arşivle.
- [ ] Liste görünümünde arşivlenen görevi bul ve geri yükle.
- [ ] Aynı görevi iki pencerede aç, birinde kaydet, sonra diğerinde kaydet: ikincisi uyarı veriyor.

## Görevlerim
- [ ] `mert@` ile gecikmiş, bugünkü, yaklaşan ve tamamlanan görevler ayrı görünüyor.
- [ ] Proje filtresi çalışıyor.

## Yetkiler (`mert@` veya `selin@` ile)
- [ ] Müşteriler görünüyor, ekleme ve düzenleme düğmeleri yok.
- [ ] Ekibinde olmadığın projede görevler salt okunur.
- [ ] Sorumlusu olduğun projeyi düzenleyebiliyorsun, sorumluyu değiştiremiyorsun.
