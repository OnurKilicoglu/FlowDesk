# FlowDesk

[![CI](https://github.com/OnurKilicoglu/FlowDesk/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/OnurKilicoglu/FlowDesk/actions/workflows/ci.yml)

[English](README.md)

FlowDesk; küçük ve orta ölçekli şirketlerin müşterilerini, projelerini, görevlerini ve ekiplerini yönettiği çok kiracılı (multi-tenant) bir B2B uygulamasıdır. ASP.NET Core 10, React ve PostgreSQL ile geliştirilmiş bir portföy projesidir.

![Dashboard](docs/screenshots/tr/dashboard.png)

| Kanban panosu | Projeler |
|---|---|
| ![Kanban panosu](docs/screenshots/tr/board.png) | ![Projeler](docs/screenshots/tr/projects.png) |
| **Müşteriler** | **Aktivite geçmişi** |
| ![Müşteriler](docs/screenshots/tr/customers.png) | ![Aktivite geçmişi](docs/screenshots/tr/activity.png) |
| **Bildirim merkezi** | **Koyu tema** |
| ![Bildirim merkezi](docs/screenshots/tr/notifications.png) | ![Koyu tema](docs/screenshots/tr/dark.png) |

<p>
  <img src="docs/screenshots/tr/login.png" alt="Giriş ekranı" width="66%">
  <img src="docs/screenshots/tr/mobile.png" alt="Telefonda dashboard" width="19%">
</p>

Görüntüler çalışan uygulamadan, kurgusal demo verileriyle alınmıştır.

## Çözdüğü problem

Birçok küçük şirket müşterilerini bir tabloda, görevlerini bir sohbet grubunda, teslim tarihlerini birinin aklında tutar. Hangi projenin geciktiğini, kimin yükünün arttığını, neyi kimin değiştirdiğini kimse göremez. FlowDesk bunları tek yerde toplar. Birden fazla şirket aynı kurulumu, birbirinin verisini göremeden kullanır.

## Özellikler

- **Workspace'ler:** bir kullanıcı birden fazlasına üye olabilir, her birinde Owner, Admin veya Member rolü taşır. Yeni üyeler tek kullanımlık, süreli bağlantılarla katılır.
- **Müşteriler:** arama, filtreleme, sıralama, not ve arşivleme. Projesi olan müşteri silinemez.
- **Projeler:** ekip, sorumlu, öncelik ve tarihler. İlerleme görevlerden hesaplanır.
- **Görevler:** sürükle bırak Kanban panosu, liste görünümü, yorum, etiket ve kişisel görev sayfası.
- **Canlı güncelleme:** başkalarının değişiklikleri sayfa yenilenmeden görünür. Çakışan düzenlemeler birbirini ezmez, kullanıcıya bildirilir.
- **Dashboard:** 7, 30 veya 90 günde tamamlanan görevler, dağılımlar, iş yükü, teslim tarihleri ve geciken projeler.
- **Bildirimler ve aktivite geçmişi:** ikisi de anlattıkları değişiklikle aynı transaction'da kaydedilir. Geçmiş değiştirilemez.
- **Arayüz:** Türkçe ve İngilizce, açık ve koyu tema; telefonda ve klavyeyle kullanılabilir.

## Teknolojiler

| Alan | Kullanılan |
|---|---|
| Backend | C#, ASP.NET Core 10 (LTS), Entity Framework Core 10, FluentValidation, Serilog |
| Frontend | React 19, TypeScript, Vite, Tailwind CSS 4, TanStack Query, React Hook Form, dnd-kit |
| Veri | PostgreSQL 17, Redis 7 |
| Canlı güncelleme | SignalR |
| Güvenlik | JWT access token, HttpOnly cookie'de dönen refresh token, PBKDF2 parola hash'i |
| Test | xUnit v3, Testcontainers, Vitest, Testing Library, MSW |
| Dağıtım | Docker Compose, nginx, GitHub Actions |

## Mimari

FlowDesk modüler bir monolittir. Bağımlılıklar içe doğrudur ve bunu bir test denetler.

```mermaid
flowchart LR
    Browser["React app"] -->|"REST and WebSocket"| Nginx["nginx"]
    Nginx --> API
    subgraph API["ASP.NET Core API"]
        direction TB
        Web["API: HTTP, SignalR, rate limits"] --> App["Application: use cases"]
        App --> Domain["Domain: entities and rules"]
        Infra["Infrastructure: EF Core, JWT, Redis"] --> App
    end
    Infra --> PG[("PostgreSQL")]
    Infra --> Redis[("Redis")]
```

### Multi-tenancy

Tüm şirketler tek veritabanı şemasını paylaşır. Onları birbirinden dört bağımsız mekanizma ayırır:

1. **Giriş:** URL'deki workspace kimliği tek başına bir şey kanıtlamaz. Her istekte üyelik veritabanından okunur; çıkarılan üye erişimini hemen kaybeder.
2. **Okuma:** genel sorgu filtresi, tenant'a ait her kaydı geçerli workspace ile sınırlar. Workspace yoksa sorgular boş döner.
3. **Yazma:** başka workspace'e ait bir satırı kaydetmek hata verir.
4. **Veritabanı:** tenant tabloları arasındaki foreign key'ler workspace kimliğini içerir. Kod hatalı olsa bile PostgreSQL, başka şirketin müşterisine bağlanan projeyi reddeder.

### Veri modeli

```mermaid
erDiagram
    USER ||--o{ WORKSPACE_MEMBER : "belongs through"
    WORKSPACE ||--|{ WORKSPACE_MEMBER : has
    WORKSPACE ||--o{ WORKSPACE_INVITATION : offers
    WORKSPACE ||--o{ CUSTOMER : owns
    WORKSPACE ||--o{ PROJECT : owns
    WORKSPACE ||--o{ AUDIT_LOG : records
    CUSTOMER |o--o{ PROJECT : orders
    PROJECT ||--o{ PROJECT_MEMBER : has
    WORKSPACE_MEMBER ||--o{ PROJECT_MEMBER : "joins as"
    PROJECT ||--o{ TASK : contains
    WORKSPACE_MEMBER |o--o{ TASK : "is assigned"
    TASK ||--o{ TASK_COMMENT : has
    USER ||--o{ NOTIFICATION : receives
    USER ||--o{ REFRESH_TOKEN : "signs in with"
```

Kararların ayrıntısı [docs/architecture.md](docs/architecture.md) dosyasında (İngilizce): kimlik doğrulama, pano sıralaması, canlı güncelleme, önbellek, audit log ve ölçülen performans.

## Çalıştırma

Docker gerekir.

1. Repoyu klonlayın ve `.env.example` dosyasını `.env` olarak kopyalayın.
2. `POSTGRES_PASSWORD` ve `JWT_SIGNING_KEY` değerlerini doldurun. Nasıl üretileceği dosyada yazıyor.
3. Örnek veri istiyorsanız `DEMO_PASSWORD` için en az 10 karakterli bir değer girin.
4. `docker compose up --build` komutunu çalıştırın.

| | Adres |
|---|---|
| Uygulama | http://localhost:8081 |
| Swagger arayüzü | http://localhost:5080/swagger |
| Sağlık kontrolü | http://localhost:5080/health/ready |

Migration'lar API başlarken uygulanır.

### Demo

`DEMO_PASSWORD` dolu ve `APP_ENVIRONMENT=Development` ise API; 5 müşteri, 8 proje ve 20 görev içeren ayrı bir workspace oluşturur. Bu parolayla giriş yapın:

| Hesap | Rol | Denemeye değer |
|---|---|---|
| `owner@flowdesk.test` | Owner | Ayarlar ve üye geçmişi dahil her şey |
| `admin@flowdesk.test` | Admin | Müşteri, proje ve üye yönetimi |
| `mert@flowdesk.test` | Member | "Online Mağaza" projesinin sorumlusu, görevlerini yönetebilir |
| `selin@flowdesk.test` | Member | İki başka projenin sorumlusu, diğerlerinde yalnızca kendi görevlerini taşır |

Canlı güncellemeyi görmek için aynı projeyi, biri gizli pencerede olmak üzere iki kullanıcıyla açın.

## Roller

Workspace'teki herkes müşterileri, projeleri, görevleri ve üyeleri görebilir. Değiştirebildikleri:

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

Bir workspace'in her zaman tam olarak bir Owner'ı vardır; ayrılmak için önce sahipliği devretmesi gerekir. Görevler yalnızca proje ekibindeki kişilere atanabilir.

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

25 Aralık 2026 sonuçları, tümü başarılı:

| Test grubu | Test sayısı |
|---|---|
| Unit | 48 |
| Integration; gerçek PostgreSQL ve Redis container'ları, gerçek SignalR istemcisi | 133 |
| Frontend | 55 |

GitHub Actions `main` dalına her push'ta ve her pull request'te aynı testleri çalıştırır, ardından imajları derleyip tüm sistemi ayağa kaldırır.

## Bilinen sınırlamalar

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

## Yol haritası

Sırada bunlar olurdu. Hiçbiri henüz yok.

- Doğrulama, parola sıfırlama ve davet için e-posta gönderimi.
- Birden fazla API örneği için SignalR backplane.
- Büyük aktivite geçmişlerinde arama için trigram indeksi.
- Workspace silme ve veri dışa aktarma.
- Görevlere dosya ekleme.

## Diğer belgeler

- [Mimari](docs/architecture.md) (İngilizce)
- [Teknik mülakat rehberi](docs/interview-guide.tr.md)
- [Manuel test listesi](docs/manual-test.tr.md)
- [Katkı rehberi](CONTRIBUTING.md) (İngilizce)

## Lisans

[MIT](LICENSE)
