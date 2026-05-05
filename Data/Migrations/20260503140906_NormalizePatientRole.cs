using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AfspraakApp.Data.Migrations
{
    /// <inheritdoc />
    public partial class NormalizePatientRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """UPDATE "Users" SET "Role" = 'Patient' WHERE "Role" = 'User';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """UPDATE "Users" SET "Role" = 'User' WHERE "Role" = 'Patient';""");
        }
    }
}
