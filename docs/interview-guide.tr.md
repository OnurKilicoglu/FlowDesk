# FlowDesk teknik mülakat rehberi

Cevaplar repodaki kodu anlatır. Her birinin sonunda bakılacak dosya veya test var; mülakatta bir iddiayı oradan gösterebilirsin.

**Bir dakikada FlowDesk:** Şirketlerin müşteri, proje ve görevlerini yönettiği çok kiracılı bir B2B uygulaması. Tek ASP.NET Core API, tek PostgreSQL, React arayüz. En çok üzerinde durulan konular: şirketlerin verilerinin birbirinden ayrılması, eşzamanlı değişikliklerde tutarlılık ve her değişikliğin kaydı.

## Mimari

### 1. Neden mikroservis değil, modüler monolit?

Tek ekip, tek veritabanı ve modüller arasında ortak transaction ihtiyacı var. Görev değişikliği, geçmiş kaydı ve bildirim birlikte yazılıyor; servislere bölünse bunun için dağıtık işlem gerekirdi. Modüller klasör ve katman sınırlarıyla ayrıldı, bu yüzden ileride bölmek mümkün. **Bedeli:** bütün uygulama birlikte dağıtılıyor ve ölçekleniyor.

Kaynak: [architecture.md](architecture.md)

### 2. Clean Architecture burada somut olarak ne sağlıyor?

Dört katman var: Domain, Application, Infrastructure, API. Bağımlılıklar içe doğru. Domain hiçbir pakete bağlı değil; Application, PostgreSQL'i, Redis'i ve HTTP'yi tanımıyor, yalnızca arayüzlerini tanımlıyor. Örneğin `IWorkspaceCache` Application'da, Redis'li hali Infrastructure'da. Bu kural sözde kalmasın diye bir test derlenmiş projelerin referanslarını denetliyor.

Kaynak: `ArchitectureTests`, `Application/Common/Abstractions.cs`

### 3. Neden repository katmanı ve MediatR yok?

`DbSet` zaten repository, `DbContext` zaten unit of work. Üzerine bir katman daha, aynı metotları yeniden yazmak olurdu. **Bedeli:** Application, EF Core soyutlamasına bağlı; ORM değiştirmek kolay olmaz. Bunu bilerek kabul ettim, çünkü sorguların çoğu EF'in sunduğu ifadelerden yararlanıyor. MediatR de birkaç metotlu servislerde takip etmesi zor bir dolaylılık eklerdi.

Kaynak: `IAppDbContext`

## Multi-tenancy

### 4. Bir şirketin başka şirketin verisini görmesini nasıl engelliyorsun?

Dört bağımsız mekanizmayla:

1. **Giriş:** `[RequireWorkspaceRole]`, URL'deki workspace için kullanıcının üyeliğini her istekte veritabanından okuyor.
2. **Okuma:** `ITenantOwned` arayüzünü taşıyan her varlığa otomatik sorgu filtresi ekleniyor. Tenant belli değilse sorgu boş dönüyor.
3. **Yazma:** `SaveChanges` öncesinde başka tenant'a ait satır varsa hata fırlatılıyor.
4. **Veritabanı:** foreign key'ler `(workspace_id, id)` çiftinden oluşuyor.

Birinde hata olsa diğeri tutuyor. Dördüncüsü uygulama kodundan tamamen bağımsız.

Kaynak: `RequireWorkspaceRoleAttribute`, `AppDbContext`, `TenantDataTests`, `WorkIsolationTests`

### 5. Neden her tenant'a ayrı veritabanı vermedin?

Ayrı veritabanı daha güçlü izolasyon sağlar ama her migration ve bağlantı havuzu müşteri sayısıyla çarpılır. Küçük şirketlere yönelik bir üründe ortak şema daha uygun. Karşılığında izolasyonu kodda ve foreign key'lerde ciddiye almak gerekiyor. Yasal olarak ayrı saklama isteyen bir müşteri gelirse karar yeniden değerlendirilir.

### 6. Üye olmayan birine neden 403 değil 404 dönüyorsun?

403, "böyle bir workspace var ama giremezsin" demektir. 404, var olmayan ile başkasına ait olanı aynı gösterir; kimlik deneyerek bilgi toplanamaz. Üye olup rolü yetmeyen ise 403 alıyor, çünkü o workspace'in varlığını zaten biliyor.

Kaynak: `Another_tenants_workspace_looks_exactly_like_a_missing_one` testi

## Kimlik doğrulama ve yetki

### 7. Token'ları nerede saklıyorsun ve neden?

Access token 15 dakika geçerli ve yalnızca sayfanın belleğinde. Refresh token HttpOnly, Secure, SameSite=Strict bir cookie'de ve yolu `/api/auth` ile sınırlı. `localStorage` kullansaydım, sayfaya sızan bir betik uzun ömürlü anahtarı okuyabilirdi. Sayfa yenilenince access token kaybolur; cookie ile yenisi alınır.

Kaynak: `RefreshTokenCookie`, `frontend/src/features/auth/session.ts`

### 8. Refresh token çalınırsa ne olur?

Her kullanımda yenisi veriliyor, eskisi "kullanıldı" olarak işaretleniyor. Kullanılmış bir token tekrar gelirse biri onu kopyalamış demektir; o oturumun tüm token'ları iptal ediliyor. Veritabanında token'ın kendisi değil SHA-256 özeti duruyor. Rastgele 256 bitlik bir değer için hızlı özet yeterli; parolalarda ise yavaş olan PBKDF2 kullanılıyor.

İki sekme aynı anda yenilerse ne olur? Tarayıcı istekleri Web Lock ile sıraya sokuyor. Sunucuda da `xmin` sayesinde yalnızca biri başarılı olabiliyor.

Kaynak: `AuthService.RefreshAsync`, `Refresh_rotates_and_reusing_the_old_token_revokes_the_session`

### 9. SameSite=Strict varken neden ayrıca CSRF kontrolü var?

SameSite "site" bazında çalışır. Başka bir alt alan adı, geliştirme sırasında `localhost`'un başka bir portu bile aynı site sayılır. Bu yüzden auth uçları tarayıcının `Sec-Fetch-Site` başlığını da denetliyor; betikler bu başlığı değiştiremez. Diğer uçlar Bearer token istediği için sahte form isteğiyle çağrılamaz.

Kaynak: `RejectCrossOriginAttribute`

### 10. Roller neden JWT'nin içinde değil?

Token'daki rol, token bitene kadar geçerli kalırdı. Birini çıkardığında 15 dakika daha erişebilirdi. Rol her istekte okunuyor; bedeli birincil anahtarla tek satırlık bir sorgu. **Sınır:** çıkış yapan kullanıcının access token'ı süresi dolana kadar geçerli, ama workspace erişimi anında kesiliyor.

Kaynak: `Role_changes_apply_to_the_next_request_with_the_same_token`

### 11. Görev yetkileri nasıl çalışıyor, API'den aşılabilir mi?

İki kaynak var: workspace rolü ve kişinin projedeki yeri. Kurallar `ProjectPolicy` içinde. Owner, Admin ve proje sorumlusu görevleri tam yönetiyor. Ekipteki Member atanmamış görev ekliyor, yalnızca kendisine atanmış görevi taşıyor ve yorum yapıyor.

Düzenleme isteğinin tamamı tek yetkiye bağlı. Alan alan izin verseydim, izinli bir alanın yanına yasak bir alan ekleyip denemek mümkün olurdu. Taşıma isteğinin modelinde ise yalnızca durum, konum ve sürüm var; fazladan gönderilen alanlar okunmuyor.

**Anlatmaya değer:** İlk sürümde Member, sorumluyu değiştirebiliyordu ve bir test bu yanlışı doğru sayıyordu. Manuel testte bulundu. Ders: testler yalnızca düşündüğün kuralı korur.

Kaynak: `ProjectPolicy`, `Team_members_cannot_change_any_field_alone_or_in_combination`

## PostgreSQL ve EF Core

### 12. N+1 sorgu olmadığını nereden biliyorsun?

Listeler `Select` ile doğrudan DTO'ya çevriliyor, ilişkili bilgiler aynı sorguda geliyor. Bunu bir test koruyor: on bir ucu az veriyle ve daha çok veriyle çağırıp istek başına sorgu sayısını karşılaştırıyor, sayı değişirse test düşüyor.

Kaynak: `The_number_of_queries_does_not_grow_with_the_data`

### 13. Türkçe aramayı nasıl çözdün?

`lower()` ile "IŞIK" ve "ışık" eşleşmez, çünkü noktasız ı İngilizce kurallarda ayrı bir harf. Veritabanına `search_fold()` fonksiyonu ekledim; harfleri küçültüyor ve Türkçe işaretleri kaldırıyor. Aranan metin de aynı fonksiyondan geçiyor. EF'e tanıtıldığı için LINQ içinde kullanılıyor ve metin parametre olarak gidiyor, SQL injection'a açık değil.

**Sınır:** kelime içinde arama indeks kullanamıyor. 100.000 geçmiş kaydında yaklaşık yarım saniye ölçtüm. Sonraki adım trigram indeksi olurdu.

Kaynak: `TextSearch`, `Lists_are_searched_filtered_sorted_and_paged`

## Eşzamanlılık

### 14. İki kişi aynı görevi aynı anda değiştirirse?

Her görevin bir sürümü var: PostgreSQL'in her güncellemede değişen `xmin` sistem sütunu. İstemci gördüğü sürümü geri gönderiyor. Arada başkası değiştirdiyse API 409 dönüyor. Arayüz yazılan metni silmiyor, "son sürümü yükle" seçeneği sunuyor.

Kilit yerine bunu seçtim, çünkü çakışma nadir ve birinin formu açık bırakması başkalarını bekletmemeli. **Sınır:** müşteri ve proje formlarında bu kontrol yok, son kaydeden geçerli.

Kaynak: `Stale_changes_are_refused_instead_of_overwriting`

### 15. Kanban sırasını nasıl saklıyorsun?

Her kartın ondalıklı bir konumu var. İki kartın arasına bırakılan kart, konumlarının ortasını alıyor; bir taşıma tek satır yazıyor. Aynı boşluğa onlarca taşımadan sonra yer kalmazsa o sütun yeniden numaralanıyor.

Aynı projedeki taşımalar, proje satırı kilitlenerek sıraya giriyor. Böylece ikisi aynı konumu hesaplayamıyor. Arayüz kartı hemen gösteriyor, sunucu reddederse geri alıyor.

Kaynak: `TaskOrdering`, `TaskService.MoveAsync`, `Order_survives_many_moves_into_the_same_gap`

### 16. Bir workspace'in sahipsiz kalması mümkün mü?

Tehlikeli durum şu: sahiplik B'ye devredilirken aynı anda B çıkarılıyor. Üyelik satırındaki `xmin` kontrolü, B'nin satırı değiştiği için silmeyi reddediyor. Kısmi benzersiz indeks de ikinci bir Owner'a izin vermiyor. Bir test bu işlemleri aynı anda gönderip sonuçta tam bir Owner kaldığını doğruluyor.

Kaynak: `Racing_transfers_and_removals_always_leave_exactly_one_owner`

## Redis

### 17. Redis'i ne için kullanıyorsun, çökerse ne oluyor?

İki iş için: başarısız giriş sayacı ve dashboard önbelleği. İkisi de Redis olmadan çalışıyor. Sayaç, API'nin belleğine geçiyor; sınır zayıflıyor ama kalkmıyor. Dashboard her seferinde veritabanından hesaplanıyor. Sağlık kontrolü bu durumda "Degraded" diyor.

Kaynak: `RedisLoginThrottle`, `Without_redis_figures_are_computed_and_always_current`

### 18. Önbelleğin eski veri göstermesini nasıl önlüyorsun?

Anahtarın içinde workspace'in sürüm numarası var. Her değişiklikten sonra numara artıyor, eski kayıtlara bir daha ulaşılmıyor. Silme yerine bunu seçmemin nedeni yarış durumu: değişiklikten önce başlayan yavaş bir istek, sonucunu eski numarayla yazıyor ve kimse okumuyor. Kayıtlar ayrıca 60 saniyede siliniyor.

Ölçüm: 50.000 görevde hesaplanan dashboard 70 ms, önbellekten 4 ms. Test ortamı [architecture.md](architecture.md#performance) içinde.

Kaynak: `RedisWorkspaceCache`

## SignalR

### 19. Canlı güncellemede yetkiyi nasıl koruyorsun?

Olaylar yalnızca kimlik taşıyor: "şu projede şu görev değişti". İstemci yeni hali API'den okuyor, bütün yetki kontrolleri orada çalışıyor. Kaçan veya iki kez gelen olay zarar vermiyor.

Bağlantı aynı anda tek workspace dinleyebiliyor ve katılırken üyelik kontrol ediliyor. Üyelik iptal edilince sunucu bağlantıyı gruptan hemen çıkarıyor. Bağlantı, token'ın süresi dolunca kapanıyor.

**Anlatmaya değer:** WebSocket token'ı adreste taşıyor. nginx'in erişim logunu kapatmıştım, ama kesinti denemesinde hata logunun adresi yazdığını gördüm ve onu da kapattım.

Kaynak: `WorkspaceHub`, `RealtimeTests`

### 20. Olay, veritabanı kaydından önce gönderilirse?

Gönderilemez. Olaylar işlem sırasında yalnızca biriktiriliyor; `AppDbContext` commit'ten sonra önce önbelleği geçersiz kılıyor, sonra yayınlıyor. İşlem geri alınırsa olaylar atılıyor.

**Sınır:** Süreç, commit ile yayın arasında çökerse olay kaybolur. Veri kaybolmaz; istemciler yeniden bağlanınca her şeyi tazeler. Kesin teslim gerekseydi outbox tablosu kullanırdım. Birden fazla API örneği için de Redis backplane gerekir.

Kaynak: `PostCommitActions`, `Nothing_is_published_when_the_change_was_not_stored`

## Audit log

### 21. Geçmişin değiştirilemediğini nasıl garanti ediyorsun?

Üç katman var: değiştiren bir uç yok, uygulama güncelleme ve silmeyi reddediyor, veritabanı tetikleyicisi doğrudan SQL'i de reddediyor. Kayıt, değişiklikle aynı transaction'da yazıldığı için biri olmadan diğeri olamıyor. E-posta, telefon, not ve yorum gibi alanların içeriği değil yalnızca adı kaydediliyor.

**Dürüst cevap:** veritabanı sahibi tetikleyiciyi kaldırabilir. Tam kanıt gerekseydi kayıtları ayrı bir sisteme göndermek gerekirdi.

Kaynak: `ActivityRecorder`, `Neither_the_application_nor_sql_can_alter_history`

## Docker, test ve CI/CD

### 22. Testlerde neden gerçek PostgreSQL kullanıyorsun?

Test edilen şeylerin çoğu veritabanının davranışı: foreign key, kısmi indeks, `xmin`, tetikleyici, sorgu filtresi. Bellek içi veritabanı bunların hiçbirini yapmaz ve yanlış güven verir. Testcontainers her koşuda temiz PostgreSQL ve Redis başlatıyor; 133 integration testi bu bilgisayarda yaklaşık 20 saniye sürüyor.

Kaynak: `ApiFixture`

### 23. CI hattın ne yapıyor?

Backend işi biçim kontrolü, derleme, unit ve integration testlerini çalıştırıyor. Frontend işi lint, test ve production build yapıyor. İkisi geçerse üçüncü iş imajları derleyip `docker compose` ile bütün sistemi kaldırıyor ve sağlık ucunu yokluyor. Otomatik dağıtım yok; CI var, CD yok.

Kaynak: `.github/workflows/ci.yml`

### 24. Container'larda güvenlik için ne yaptın?

İmajlar çok aşamalı; SDK ve kaynak kod son imajda yok. API ve nginx root olmayan kullanıcıyla çalışıyor. Portlar yalnızca `127.0.0.1`'e açık. Parolalar `.env` dosyasından geliyor; JWT anahtarı boş veya kısaysa API başlamıyor.

Kaynak: `backend/Dockerfile`, `docker-compose.yml`, `JwtOptions`

## Zorlayıcı sorular

### 25. On kat büyüse ilk ne bozulur?

Sırasıyla: geçmişte metin araması (ölçtüm, yavaşlıyor), çok büyük panolar (bütün kartlar tek seferde geliyor) ve tek API örneği (SignalR grupları bellekte). Çözümler: trigram indeksi, sütun başına sayfalama, SignalR backplane. Migration'ları da API başlangıcından ayrı bir dağıtım adımına taşırdım.

### 26. Baştan yapsan neyi farklı yapardın?

Yetki matrisini koddan önce yazıp onaylatırdım. Görev yetkileri iki kez sıkılaştırıldı; ikisi de baştan netleşebilirdi. Müşteri ve proje formlarına da görevlerdeki sürüm kontrolünü en baştan koyardım.

### 27. Yapay zekâ desteği kullandın mı?

Commit'lerde ortak yazar olarak görünüyor, bu yüzden açık cevap ver. Hangi kararları senin verdiğini (kapsam, yetki kuralları, manuel testte bulunan açık) ve kodu nasıl doğruladığını anlat. Buradaki her cevabı kendi cümlelerinle, ilgili dosyayı açarak tekrarlayabilmelisin.
