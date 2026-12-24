# Manuel test listesi

Demo hesaplar: `owner@`, `admin@`, `mert@`, `selin@flowdesk.test`. Parola `.env` dosyasındaki `DEMO_PASSWORD` değeridir.

## Aşama 4: dashboard, canlı güncelleme, bildirim, geçmiş

İki tarayıcı penceresi aç: birinde `owner@`, gizli pencerede `mert@` ile giriş yap.

### Dashboard
- [ ] Giriş yapınca Dashboard açılıyor; sayılar Müşteriler ve Projeler sayfalarıyla tutuyor.
- [ ] 7, 30 ve 90 gün düğmeleri grafiği değiştiriyor; sütunların üzerine gelince değer görünüyor.
- [ ] "Tablo olarak göster" ve "Bu sayılar nasıl hesaplanıyor?" açılıyor.
- [ ] Bir görevi Tamamlandı'ya taşıyıp Dashboard'a dönünce sayı artıyor.

### Canlı güncelleme (sayfayı yenilemeden)
- [ ] İki pencerede aynı projeyi aç. `owner@` kart taşıyınca `mert@` penceresinde de taşınıyor.
- [ ] Aynı sütunda sıra değişikliği, yeni görev ve proje adı değişikliği diğer pencerede görünüyor.
- [ ] `mert@` bir görev panelini açıkken `owner@` yorum yapınca yorum panelde beliriyor.
- [ ] `mert@`, sorumlusu olduğu "Online Mağaza" projesinde bir görevin başlığını değiştirip kaydetmeden, `owner@` aynı görevi kaydedince uyarı çıkıyor ve yazılan metin kaybolmuyor.
- [ ] `docker compose stop api` sonrası "yeniden bağlanılıyor" yazısı çıkıyor; `docker compose start api` ile kendiliğinden düzeliyor.

### Bildirimler
- [ ] `owner@`, `mert@` kişisine görev atayınca zildeki sayı anında artıyor.
- [ ] Bildirime tıklayınca ilgili görev açılıyor ve okundu oluyor; "Tümünü okundu işaretle" çalışıyor.
- [ ] Aynı göreve art arda üç yorum tek bildirimde toplanıyor.
- [ ] Çıkıp yeniden girince bildirimler duruyor.

### Aktivite geçmişi
- [ ] Yapılan işlemler kişi, zaman ve değişen alanlarla listeleniyor; arama ve filtreler çalışıyor.
- [ ] `mert@` tür listesinde Üyeler ve Davetler seçeneklerini görmüyor.
- [ ] `owner@`, test için davet ettiğin bir üyeyi çıkarınca o kişinin açık sayfası "Erişiminiz yok" ekranına dönüyor.

## Genel
- [ ] Kendi hesabınla giriş yapınca eski workspace'lerin ve üyelerin duruyor.
- [ ] Sol menüde Dashboard, Müşteriler, Projeler, Görevlerim, Üyeler, Aktivite geçmişi, Ayarlar (yalnızca Owner) ve Hesap var.
- [ ] Sağ üstte bildirim, tema, dil ve profil kontrolleri var; sol menüde yalnızca workspace seçimi ve sayfalar bulunuyor.
- [ ] Dil (dünya ikonu) ve tema (güneş/ay) seçimi sayfa yenilenince ve çıkıştan sonra hatırlanıyor.
- [ ] Üstteki menüler yalnızca klavyeyle de kullanılabiliyor (Enter, ok tuşları, Esc).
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
- [ ] `selin@` ile "Müşteri Portalı" projesinde yeni görev penceresinde atanan kişi ve durum sorulmuyor; görev atanmamış olarak Yapılacak sütununda açılıyor.
- [ ] `selin@` yalnızca kendisine atanmış kartları taşıyabiliyor; diğer kartlarda taşıma düğmesi yok.
- [ ] `selin@` kendi görevinde bile başlık, açıklama, tarih, öncelik ve etiketleri değiştiremiyor, arşivleyemiyor; yorum yapabiliyor.
- [ ] `mert@`, sorumlusu olduğu "Online Mağaza" projesinde görevleri düzenleyip atayabiliyor ve arşivleyebiliyor.
- [ ] Sorumlusu olduğun projeyi düzenleyebiliyorsun, sorumluyu değiştiremiyorsun.
