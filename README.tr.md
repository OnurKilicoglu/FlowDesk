# FlowDesk

[English](README.md)

Müşteri, proje ve görev yönetimi için çok kiracılı (multi-tenant) B2B uygulaması. ASP.NET Core 10, React ve PostgreSQL ile geliştiriliyor.

**Durum: 5 aşamadan 2'si tamam.** Hesaplar, workspace'ler, üyeler, roller ve davetler çalışıyor. Aşağıda "planlandı" yazan hiçbir şey henüz yok.

| Aşama | Kapsam | Durum |
|---|---|---|
| 1 | Mimari, veri modeli, Docker, kimlik doğrulama, hesap sayfası | Tamamlandı |
| 2 | Workspace, tenant çözümleme, roller, davetler | Tamamlandı |
| 3 | Müşteriler, projeler, Kanban görevleri | Planlandı |
| 4 | Dashboard, gerçek zamanlı bildirimler, audit log | Planlandı |
| 5 | Demo verileri, ekran görüntüleri, güvenlik incelemesi | Planlandı |

## Çalıştırma

Docker gerekir.

1. `.env.example` dosyasını `.env` olarak kopyalayıp iki boş değeri doldurun. Nasıl üretileceği dosyada yazıyor.
2. `docker compose up --build` komutunu çalıştırın.
3. http://localhost:8081 adresini açıp hesap oluşturun.

Swagger arayüzü http://localhost:5080/swagger adresinde. Migration'lar API başlarken uygulanır.

## Roller

| | Owner | Admin | Member |
|---|---|---|---|
| Workspace'i ve üyelerini görme | Evet | Evet | Evet |
| Workspace'ten ayrılma | Devrettikten sonra | Evet | Evet |
| Member davet etme ve çıkarma | Evet | Evet | Hayır |
| Admin davet etme ve çıkarma | Evet | Hayır | Hayır |
| Rol değiştirme | Evet | Hayır | Hayır |
| Workspace adını değiştirme, sahipliği devretme | Evet | Hayır | Hayır |

Bir workspace'in her zaman tam olarak bir Owner'ı vardır. İki kişiyle denemek için bir e-posta adresi davet edin, bağlantıyı kopyalayıp gizli pencerede açın. FlowDesk e-posta göndermez.

## Geliştirme

.NET 10 SDK, Node.js 24 veya üzeri ve Docker gerekir.

```bash
docker compose up -d postgres redis

# API: http://localhost:5080. Parola, .env dosyanızdaki değerdir.
cd backend/src/FlowDesk.API
dotnet user-secrets set "ConnectionStrings:Database" "Host=localhost;Port=5433;Database=flowdesk;Username=flowdesk;Password=<POSTGRES_PASSWORD>"
dotnet user-secrets set "ConnectionStrings:Redis" "127.0.0.1:6380"
dotnet user-secrets set "Jwt:SigningKey" "<en az 32 rastgele karakter>"
dotnet user-secrets set "Database:MigrateOnStartup" "true"
dotnet run

# Web: http://localhost:5173, ikinci terminalde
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

[Mimari](docs/architecture.md) (İngilizce): sistem ve ER diyagramları, kimlik doğrulama akışı, tenant izolasyonu ve kararların gerekçeleri.

## Bilinen limitler

- Proje e-posta göndermediği için e-posta doğrulama ve parola sıfırlama yok.
- Access token, çıkış yapılsa veya parola değişse bile süresi dolana kadar (en fazla 15 dakika) geçerlidir. Refresh token'lar anında iptal edilir. Üyelik her istekte kontrol edildiği için workspace erişimi de anında biter.
- Başarısız girişler hesap ve adres çifti başına sınırlanır. Tek hesaba çok sayıda adresten saldıran biri yalnızca yavaşlatılır.
- Redis'e erişilemezken başarısız girişler her API örneğinin belleğinde sayılır. Sınır bu sürede örnek başına geçerlidir ve yeniden başlatmada sıfırlanır.
- E-postalar doğrulanmadığı için davet, yalnızca kişinin bağlantıya ve davet edilen adresle açılmış bir hesaba sahip olduğunu kanıtlar.
- Workspace silme henüz yok. Rol ve üyelik değişiklikleri uygulama loguna yazılıyor; audit log ekranı 4. aşamada.
- Migration'ı başlangıçta çalıştırmak tek API örneği için uygundur. Ölçeklerken ayrı bir dağıtım adımı olmalıdır.
- TLS'in container'ların önündeki bir proxy'de sonlanması beklenir.

## Lisans

[MIT](LICENSE)
