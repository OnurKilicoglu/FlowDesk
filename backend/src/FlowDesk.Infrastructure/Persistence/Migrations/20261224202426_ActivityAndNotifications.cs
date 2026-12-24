using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlowDesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ActivityAndNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Mirrors LocalTime.DayOf. STABLE, because time zone rules can change with an update.
            migrationBuilder.Sql("""
                CREATE FUNCTION local_day(instant timestamptz, time_zone text) RETURNS date
                LANGUAGE sql STABLE STRICT PARALLEL SAFE
                RETURN (instant AT TIME ZONE time_zone)::date;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_workspace_members_workspace_id_recipient_id",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_workspace_id_recipient_id_created_at",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_workspace_id_entity_type_entity_id",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "message",
                table: "notifications");

            migrationBuilder.AddColumn<Guid>(
                name: "actor_id",
                table: "notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "dedup_key",
                table: "notifications",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "detail",
                table: "notifications",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "occurrences",
                table: "notifications",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<Guid>(
                name: "project_id",
                table: "notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subject",
                table: "notifications",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "entity_type",
                table: "audit_logs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);

            migrationBuilder.AddColumn<string>(
                name: "changes",
                table: "audit_logs",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "audit_logs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "project_id",
                table: "audit_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_tasks_workspace_id_completed_at",
                table: "tasks",
                columns: new[] { "workspace_id", "completed_at" },
                filter: "completed_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_actor_id",
                table: "notifications",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_dedup_key",
                table: "notifications",
                columns: new[] { "recipient_id", "dedup_key" },
                unique: true,
                filter: "dedup_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_id_created_at",
                table: "notifications",
                columns: new[] { "recipient_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_single_unread",
                table: "notifications",
                columns: new[] { "recipient_id", "type", "task_id" },
                unique: true,
                filter: "read_at IS NULL AND dedup_key IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_workspace_id_entity_id_occurred_at",
                table: "audit_logs",
                columns: new[] { "workspace_id", "entity_id", "occurred_at" });

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_users_actor_id",
                table: "notifications",
                column: "actor_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_users_recipient_id",
                table: "notifications",
                column: "recipient_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_workspaces_workspace_id",
                table: "notifications",
                column: "workspace_id",
                principalTable: "workspaces",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            // History is append-only for every client of the database. The one exception is a row whose
            // workspace is already gone, which means the whole workspace is being deleted.
            migrationBuilder.Sql("""
                CREATE FUNCTION reject_audit_log_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'DELETE' AND NOT EXISTS (SELECT 1 FROM workspaces WHERE id = OLD.workspace_id) THEN
                        RETURN OLD;
                    END IF;
                    RAISE EXCEPTION 'audit_logs is append-only' USING ERRCODE = 'insufficient_privilege';
                END $$;
                CREATE TRIGGER audit_logs_append_only BEFORE UPDATE OR DELETE ON audit_logs
                    FOR EACH ROW EXECUTE FUNCTION reject_audit_log_change();
                CREATE FUNCTION reject_audit_log_truncate() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'audit_logs is append-only' USING ERRCODE = 'insufficient_privilege';
                END $$;
                CREATE TRIGGER audit_logs_no_truncate BEFORE TRUNCATE ON audit_logs
                    FOR EACH STATEMENT EXECUTE FUNCTION reject_audit_log_truncate();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER audit_logs_no_truncate ON audit_logs;
                DROP TRIGGER audit_logs_append_only ON audit_logs;
                DROP FUNCTION reject_audit_log_truncate();
                DROP FUNCTION reject_audit_log_change();
                DROP FUNCTION local_day(timestamptz, text);
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_users_actor_id",
                table: "notifications");

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_users_recipient_id",
                table: "notifications");

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_workspaces_workspace_id",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_tasks_workspace_id_completed_at",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_notifications_actor_id",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_dedup_key",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_recipient_id_created_at",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_notifications_single_unread",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_workspace_id_entity_id_occurred_at",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "actor_id",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "dedup_key",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "detail",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "occurrences",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "project_id",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "subject",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "changes",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "name",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "project_id",
                table: "audit_logs");

            migrationBuilder.AddColumn<string>(
                name: "message",
                table: "notifications",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "entity_type",
                table: "audit_logs",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_workspace_id_recipient_id_created_at",
                table: "notifications",
                columns: new[] { "workspace_id", "recipient_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_workspace_id_entity_type_entity_id",
                table: "audit_logs",
                columns: new[] { "workspace_id", "entity_type", "entity_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_workspace_members_workspace_id_recipient_id",
                table: "notifications",
                columns: new[] { "workspace_id", "recipient_id" },
                principalTable: "workspace_members",
                principalColumns: new[] { "workspace_id", "user_id" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
