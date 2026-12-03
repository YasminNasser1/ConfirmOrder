using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConfirmOrder.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddBundlesPrepaidAndVoiceFallback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CurrentBundle",
                table: "Tenants",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "EnableAiVoiceFallback",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnablePrepaidUpsell",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "PrepaidDiscountPercent",
                table: "Tenants",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "VoiceCallFallbackDelayMinutes",
                table: "Tenants",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountedTotalAmount",
                table: "Orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaidWithMethod",
                table: "Orders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentCheckoutUrl",
                table: "Orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaymentStatus",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PaymentTransactionId",
                table: "Orders",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrepaidDiscountPercent",
                table: "Orders",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VoiceCallAttemptedAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VoiceCallStatus",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "VoiceFallbackReason",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "VoiceCallLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerPhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ExternalCallId = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Transcript = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CustomerDecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DurationSeconds = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoiceCallLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VoiceCallLogs_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VoiceCallLogs_OrderId",
                table: "VoiceCallLogs",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_VoiceCallLogs_TenantId_OrderId_CreatedAt",
                table: "VoiceCallLogs",
                columns: new[] { "TenantId", "OrderId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VoiceCallLogs");

            migrationBuilder.DropColumn(
                name: "CurrentBundle",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "EnableAiVoiceFallback",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "EnablePrepaidUpsell",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PrepaidDiscountPercent",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "VoiceCallFallbackDelayMinutes",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "DiscountedTotalAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaidAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaidWithMethod",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentCheckoutUrl",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentStatus",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentTransactionId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PrepaidDiscountPercent",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "VoiceCallAttemptedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "VoiceCallStatus",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "VoiceFallbackReason",
                table: "Orders");
        }
    }
}
