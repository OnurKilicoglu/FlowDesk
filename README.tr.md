# FlowDesk

[English](README.md)

Müşteri, proje ve görev yönetimi için çok kiracılı (multi-tenant) B2B uygulaması. ASP.NET Core 10, React ve PostgreSQL ile geliştiriliyor.

**Durum: 5 aşamadan 1.'si tamam.** Kimlik doğrulama, hesap yönetimi ve veri modelinin tamamı çalışıyor. Aşağıda "planlandı" yazan hiçbir şey henüz yok.

| Aşama | Kapsam | Durum |
|---|---|---|
| 1 | Mimari, veri modeli, Docker, kimlik doğrulama, hesap sayfası | Tamamlandı |
| 2 | Workspace, tenant çözümleme, roller | Planlandı |
| 3 | Müşteriler, projeler, Kanban görevleri | Planlandı |
| 4 | Dashboard, gerçek zamanlı bildirimler, audit log | Planlandı |
| 5 | Demo verileri, ekran görüntüleri, güvenlik incelemesi | Planlandı |

## Çalıştırma

Docker gerekir.

1. `.env.example` dosyasını `.env` olarak kopyalayıp iki boş değeri doldurun. Nasıl üretileceği dosyada yazıyor.
2. `docker compose up --build` komutunu çalıştırın.
3. http://localhost:8081 adresini açıp hesap oluşturun.

Swagger arayüzü http://localhost:5080/swagger adresinde. Migration'lar API başlarken uygulanır.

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
- Access token, çıkış yapılsa veya parola değişse bile süresi dolana kadar (en fazla 15 dakika) geçerlidir. Refresh token'lar anında iptal edilir.
- Başarısız girişler hesap ve adres çifti başına sınırlanır. Tek hesaba çok sayıda adresten saldıran biri yalnızca yavaşlatılır.
- Migration'ı başlangıçta çalıştırmak tek API örneği için uygundur. Ölçeklerken ayrı bir dağıtım adımı olmalıdır.
- TLS'in container'ların önündeki bir proxy'de sonlanması beklenir.

## Lisans

[MIT](LICENSE)
