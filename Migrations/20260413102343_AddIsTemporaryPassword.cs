using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LoanDefaultSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddIsTemporaryPassword : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Predictions_AspNetUsers_UserId",
                table: "Predictions");

            migrationBuilder.AddColumn<bool>(
                name: "IsTemporaryPassword",
                table: "BankCustomers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_LoanApplicationRequests_CustomerId",
                table: "LoanApplicationRequests",
                column: "CustomerId");

            migrationBuilder.AddForeignKey(
                name: "FK_LoanApplicationRequests_BankCustomers_CustomerId",
                table: "LoanApplicationRequests",
                column: "CustomerId",
                principalTable: "BankCustomers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Predictions_AspNetUsers_UserId",
                table: "Predictions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LoanApplicationRequests_BankCustomers_CustomerId",
                table: "LoanApplicationRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_Predictions_AspNetUsers_UserId",
                table: "Predictions");

            migrationBuilder.DropIndex(
                name: "IX_LoanApplicationRequests_CustomerId",
                table: "LoanApplicationRequests");

            migrationBuilder.DropColumn(
                name: "IsTemporaryPassword",
                table: "BankCustomers");

            migrationBuilder.AddForeignKey(
                name: "FK_Predictions_AspNetUsers_UserId",
                table: "Predictions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
