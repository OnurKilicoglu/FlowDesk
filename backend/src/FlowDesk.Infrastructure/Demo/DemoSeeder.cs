using FlowDesk.Application.Auth;
using FlowDesk.Domain.Common;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Projects;
using FlowDesk.Domain.Tasks;
using FlowDesk.Domain.Users;
using FlowDesk.Domain.Workspaces;
using FlowDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlowDesk.Infrastructure.Demo;

/// <summary>
/// Creates one separate workspace with fictional people and work. It never touches existing
/// workspaces and does nothing when the demo workspace is already there. The host calls it only in
/// the Development environment and only when a demo password is configured.
/// </summary>
public sealed class DemoSeeder(
    AppDbContext db, TenantContext tenant, IPasswordService passwords, TimeProvider clock, ILogger<DemoSeeder> logger)
{
    // Generated slugs end in six hex digits, so no user's workspace can have this one.
    public const string WorkspaceSlug = "flowdesk-demo";

    public async Task SeedAsync(string password, CancellationToken ct = default)
    {
        if (await db.Workspaces.AnyAsync(w => w.Slug == WorkspaceSlug, ct))
            return;

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        User Person(string name, string mailbox)
        {
            var user = User.Register($"{mailbox}@flowdesk.test", name, now);
            user.SetPasswordHash(passwords.Hash(user, password));
            return user;
        }

        var owner = Person("Deniz Aydın", "owner");
        var admin = Person("Ece Yalın", "admin");
        var mert = Person("Mert Sezer", "mert");
        var selin = Person("Selin Koral", "selin");

        var workspace = Workspace.Create("FlowDesk Demo", WorkspaceSlug, owner.Id, now);
        tenant.Enter(workspace.Id, WorkspaceRole.Owner);
        db.AddRange(owner, admin, mert, selin, workspace,
            new WorkspaceMember(workspace.Id, admin.Id, WorkspaceRole.Admin, now),
            new WorkspaceMember(workspace.Id, mert.Id, WorkspaceRole.Member, now),
            new WorkspaceMember(workspace.Id, selin.Id, WorkspaceRole.Member, now));

        Customer Client(string name, string contact, string industry, string city, CustomerStatus status, string? notes = null)
        {
            var customer = new Customer(workspace.Id, name, status, now);
            var domain = Application.Workspaces.WorkspaceSlug.From(name.Split(' ')[0]);
            customer.Update(new CustomerDetails(
                name, contact, $"info@{domain}.example", "+90 212 555 01 00", industry, city, notes, status), now);
            db.Add(customer);
            return customer;
        }

        var mavi = Client("Mavi Rota Lojistik", "Kerem Aksu", "Lojistik", "Izmir", CustomerStatus.Active, "Aylık durum toplantısı istiyor.");
        var nova = Client("Nova Optik", "Lara Tunç", "Perakende", "Ankara", CustomerStatus.Active);
        var pera = Client("Pera Atölye", "Can Erdem", "Tasarım", "İstanbul", CustomerStatus.Active);
        var yesil = Client("Yeşil Vadi Tarım", "Nil Orhan", "Tarım", "Bursa", CustomerStatus.Lead, "Teklif bekliyor.");
        Client("Kuzey Enerji", "Baran Ata", "Enerji", "Samsun", CustomerStatus.Inactive);

        Project Work(string name, Customer? customer, User lead, User[] team, Priority priority, ProjectStatus status,
            int start, int due, string? description = null)
        {
            var project = new Project(workspace.Id, name, lead.Id, customer?.Id,
                today.AddDays(start), today.AddDays(due), priority, now);
            project.Update(new ProjectDetails(name, description, customer?.Id, lead.Id,
                today.AddDays(start), today.AddDays(due), priority, status), now);
            db.Add(project);
            db.AddRange(team.Append(lead).Distinct().Select(u => new ProjectMember(workspace.Id, project.Id, u.Id, now)));
            return project;
        }

        var portal = Work("Müşteri Portalı", mavi, admin, [mert, selin], Priority.High, ProjectStatus.Active, -30, 20,
            "Sevkiyatların çevrimiçi takibi.");
        var store = Work("Online Mağaza", nova, mert, [selin], Priority.Urgent, ProjectStatus.Active, -20, 10);
        var brand = Work("Marka Yenileme", pera, selin, [mert], Priority.Medium, ProjectStatus.Active, -10, 30);
        Work("Saha Uygulaması", yesil, admin, [mert], Priority.Medium, ProjectStatus.Planned, 7, 60);
        Work("Depo Entegrasyonu", mavi, admin, [mert], Priority.Low, ProjectStatus.OnHold, -40, 45);
        var fair = Work("Fuar Standı", pera, selin, [], Priority.Medium, ProjectStatus.Completed, -60, -5);
        Work("Sadakat Programı", nova, admin, [], Priority.Low, ProjectStatus.Cancelled, -50, 5);
        var intranet = Work("İç Süreçler", null, owner, [admin, selin], Priority.Low, ProjectStatus.Active, -15, 40);

        var position = 0m;
        TaskItem Item(Project project, string title, TaskItemStatus status, Priority priority, User? assignee, int? due,
            params string[] labels)
        {
            var task = new TaskItem(workspace.Id, project.Id, title, project.OwnerId, assignee?.Id, priority, null, now);
            task.Update(new TaskDetails(title, null, assignee?.Id, priority, null,
                due is { } days ? today.AddDays(days) : null, labels), now);
            // Spread over the past weeks, so the dashboard has a history to show.
            var completedAt = status == TaskItemStatus.Done ? now.AddDays(Math.Min(0, due ?? 0)) : now;
            task.MoveTo(status, position += TaskOrdering.Step, completedAt);
            db.Add(task);
            return task;
        }

        Item(portal, "Giriş ekranını tasarla", TaskItemStatus.Done, Priority.Medium, selin, -12, "tasarım");
        Item(portal, "Sevkiyat API'sini bağla", TaskItemStatus.InProgress, Priority.Urgent, mert, 0, "backend", "api");
        var map = Item(portal, "Harita görünümünü ekle", TaskItemStatus.Review, Priority.High, mert, -2, "frontend");
        Item(portal, "Bildirim metinlerini yaz", TaskItemStatus.ToDo, Priority.Low, selin, 6, "içerik");
        Item(portal, "Yük testini planla", TaskItemStatus.ToDo, Priority.Medium, null, 12, "test");
        Item(store, "Ürün listesini aktar", TaskItemStatus.Done, Priority.High, mert, -6, "veri");
        Item(store, "Sepet hesaplamasını düzelt", TaskItemStatus.InProgress, Priority.Urgent, selin, -1, "hata");
        Item(store, "Kargo seçeneklerini tanımla", TaskItemStatus.ToDo, Priority.High, mert, 1);
        Item(store, "Ürün fotoğraflarını seç", TaskItemStatus.Review, Priority.Medium, selin, 3, "içerik");
        Item(store, "SEO kontrolü yap", TaskItemStatus.ToDo, Priority.Low, null, null, "seo");
        Item(brand, "Rakip analizi", TaskItemStatus.Done, Priority.Medium, selin, -7, "araştırma");
        Item(brand, "Logo alternatifleri", TaskItemStatus.Review, Priority.High, selin, 0, "tasarım");
        Item(brand, "Renk paletini belirle", TaskItemStatus.InProgress, Priority.Medium, mert, 4, "tasarım");
        Item(brand, "Kurumsal kılavuzu hazırla", TaskItemStatus.ToDo, Priority.Low, selin, 18);
        Item(fair, "Stand çizimini onaylat", TaskItemStatus.Done, Priority.High, selin, -20);
        Item(fair, "Broşürleri bastır", TaskItemStatus.Done, Priority.Medium, selin, -12);
        Item(intranet, "İzin sürecini belgele", TaskItemStatus.InProgress, Priority.Low, admin, 5, "doküman");
        Item(intranet, "Araç envanterini çıkar", TaskItemStatus.ToDo, Priority.Medium, selin, -3);
        Item(intranet, "Karşılama rehberini yaz", TaskItemStatus.ToDo, Priority.Low, owner, 0, "doküman");
        Item(intranet, "Yedekleme planını gözden geçir", TaskItemStatus.Review, Priority.High, admin, 2, "güvenlik");

        db.Add(new TaskComment(workspace.Id, map.Id, admin.Id, "Mobil görünümü de kontrol edelim.", now));
        db.Add(new TaskComment(workspace.Id, map.Id, mert.Id, "Bugün ekliyorum.", now.AddMinutes(5)));

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Demo workspace {Slug} created", WorkspaceSlug);
    }
}
