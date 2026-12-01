using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RealEstateAgency.Migrations
{
    /// <inheritdoc />
    public partial class AddPropertyToRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PropertyId",
                table: "Requests",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Requests_PropertyId",
                table: "Requests",
                column: "PropertyId");

            migrationBuilder.AddForeignKey(
                name: "FK_Requests_Properties_PropertyId",
                table: "Requests",
                column: "PropertyId",
                principalTable: "Properties",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Requests_Properties_PropertyId",
                table: "Requests");

            migrationBuilder.DropIndex(
                name: "IX_Requests_PropertyId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "PropertyId",
                table: "Requests");
        }
    }
}
