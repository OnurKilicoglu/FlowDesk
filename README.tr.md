# FlowDesk

[English](README.md)

Müşteri, proje ve görev yönetimi için çok kiracılı (multi-tenant) B2B uygulaması. ASP.NET Core 10, React ve PostgreSQL ile geliştiriliyor.

**Durum: 5 aşamadan 4'ü tamam.** Hesaplar, workspace'ler, roller, müşteriler, projeler, Kanban görevleri, dashboard, canlı güncelleme, bildirimler ve aktivite geçmişi Türkçe ve İngilizce çalışıyor. Aşağıda "planlandı" yazan hiçbir şey henüz yok.

| Aşama | Kapsam | Durum |
|---|---|---|
| 1 | Mimari, veri modeli, Docker, kimlik doğrulama, hesap sayfası | Tamamlandı |
| 2 | Workspace, tenant çözümleme, roller, davetler | Tamamlandı |
| 3 | Müşteriler, projeler, Kanban görevleri, Türkçe ve İngilizce | Tamamlandı |
| 4 | Dashboard, canlı güncelleme, bildirimler, audit log | Tamamlandı |
| 5 | Demo verileri, ekran görüntüleri, güvenlik incelemesi | Planlandı |

## Çalıştırma

Docker gerekir.

1. `.env.example` dosyasını `.env` olarak kopyalayıp iki boş değeri doldurun. Nasıl üretileceği dosyada yazıyor.
2. `docker compose up --build` komutunu çalıştırın.
3. http://localhost:8081 adresini açıp hesap oluşturun.

Swagger arayüzü http://localhost:5080/swagger adresinde. Migration'lar API başlarken uygulanır.

### Demo workspace

Başlatmadan önce `.env` içinde `DEMO_PASSWORD` değerini doldurun (`APP_ENVIRONMENT=Development` ile birlikte). API; 5 müşteri, 8 proje ve 20 görev içeren ayrı bir workspace oluşturur, var olan workspace'lere dokunmaz. Bu parolayla `owner@flowdesk.test`, `admin@flowdesk.test`, `mert@flowdesk.test` veya `selin@flowdesk.test` olarak giriş yapın; son ikisi Member rolündedir.

## Roller

Workspace'teki herkes tüm müşterileri, projeleri, görevleri ve üyeleri görebilir. Değiştirebildikleri:

| | Owner | Admin | Proje sorumlusu (Member) | Ekip üyesi | Diğer Member |
|---|---|---|---|---|---|
| Dashboard ile müşteri, proje ve görev geçmişini görme | Evet | Evet | Evet | Evet | Evet |
| Üye, rol ve davet geçmişini görme | Evet | Evet | Hayır | Hayır | Hayır |
| Müşteri oluşturma, düzenleme, arşivleme, silme | Evet | Evet | Hayır | Hayır | Hayır |
| Proje oluşturma, silme, sorumlu seçme | Evet | Evet | Hayır | Hayır | Hayır |
| Projeyi ve ekibini düzenleme | Evet | Evet | Kendi projesi | Hayır | Hayır |
| Görev oluşturma | Evet | Evet | Kendi projesi | Ekibinde olduğu projeler, atanmamış ve Yapılacak durumunda | Hayır |
| Görevin durumunu ve panodaki yerini değiştirme | Evet | Evet | Kendi projesi | Yalnızca kendisine atanmış görevler | Hayır |
| Görevlere yorum yapma | Evet | Evet | Kendi projesi | Ekibinde olduğu projeler | Hayır |
| Görev düzenleme, atama, arşivleme, geri yükleme | Evet | Evet | Kendi projesi | Hayır | Hayır |
| Member davet etme ve çıkarma | Evet | Evet | Hayır | Hayır | Hayır |
| Admin davet etme ve çıkarma, rol değiştirme | Evet | Hayır | Hayır | Hayır | Hayır |
| Workspace adını değiştirme, sahipliği devretme | Evet | Hayır | Hayır | Hayır | Hayır |

Bir workspace'in her zaman tam olarak bir Owner'ı vardır; ayrılmak için önce sahipliği devretmesi gerekir. Görevler yalnızca proje ekibindeki kişilere atanabilir. Rolleri iki kişiyle denemek için bir e-posta adresi davet edin, bağlantıyı kopyalayıp gizli pencerede açın. FlowDesk e-posta göndermez.

## Geliştirme

.NET 10 SDK, Node.js 24 veya üzeri ve Docker gerekir.

```bash
docker compose up -d postgres redis
docker compose stop api web        # tüm sistem çalışıyorsa 5080 portunu boşaltır
node scripts/dev-secrets.mjs       # değerleri .env'den alır, bir kez yeterli

# API: http://localhost:5080
cd backend/src/FlowDesk.API
dotnet run

# Web: http://localhost:5180, ikinci terminalde
cd frontend
npm install
npm run dev
```

Model değişikliğinden sonra migration eklemek için `backend` klasöründe:

```bash
dotnet ef migrations add <Ad> -p src/FlowDesk.Infrastructure -s src/FlowDesk.API -o Persistence/Migrations
```

## Testler

```bash
cd backend
dotnet test --project tests/FlowDesk.UnitTests
dotnet test --project tests/FlowDesk.IntegrationTests   # Docker açık olmalı

cd ../frontend
npm run lint
npm test
npm run build
```

Integration testleri gerçek API'yi geçici PostgreSQL ve Redis container'larına karşı çalıştırır.

## Dokümantasyon

[Mimari](docs/architecture.md) (İngilizce): sistem ve ER diyagramları, kimlik doğrulama akışı, tenant izolasyonu, canlı güncelleme, dashboard kuralları, ölçülen performans ve kararların gerekçeleri. Elle deneme için [manuel test listesi](docs/manual-test.tr.md).

## Bilinen limitler

- Proje e-posta göndermediği için e-posta doğrulama ve parola sıfırlama yok.
- Access token, çıkış yapılsa veya parola değişse bile süresi dolana kadar (en fazla 15 dakika) geçerlidir. Refresh token'lar anında iptal edilir. Üyelik her istekte kontrol edildiği için workspace erişimi de anında biter.
- Başarısız girişler hesap ve adres çifti başına sınırlanır. Tek hesaba çok sayıda adresten saldıran biri yalnızca yavaşlatılır.
- Redis'e erişilemezken başarısız girişler her API örneğinin belleğinde sayılır. Sınır bu sürede örnek başına geçerlidir ve yeniden başlatmada sıfırlanır.
- E-postalar doğrulanmadığı için davet, yalnızca kişinin bağlantıya ve davet edilen adresle açılmış bir hesaba sahip olduğunu kanıtlar.
- Bir projenin panosu tüm güncel görevleri tek seferde yükler. Yüzlerce görev için uygundur, binlercesi için değil.
- Canlı güncelleme tek API örneğinde çalışır. Birden fazla örnek için SignalR backplane gerekir.
- Aktivite geçmişinde metin araması workspace'in tüm geçmişini okur. 100.000 kayıtta yaklaşık yarım saniye sürdü.
- Geçmiş 4. aşamayla başlar; önceki değişiklikler kaydedilmemiştir.
- Aynı müşteriyi veya projeyi iki kişi aynı anda düzenlerse son kaydeden geçerli olur. Görevlerde bu durum algılanır ve eski düzenleme reddedilir.
- Workspace silme henüz yok.
- Migration'ı başlangıçta çalıştırmak tek API örneği için uygundur. Ölçeklerken ayrı bir dağıtım adımı olmalıdır.
- TLS'in container'ların önündeki bir proxy'de sonlanması beklenir.

## Lisans

[MIT](LICENSE)
