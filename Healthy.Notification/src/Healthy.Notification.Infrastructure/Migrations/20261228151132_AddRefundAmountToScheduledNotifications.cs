using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Healthy.Notification.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRefundAmountToScheduledNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AmountXof",
                table: "ScheduledNotifications",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AmountXof",
                table: "ScheduledNotifications");
        }
    }
}
