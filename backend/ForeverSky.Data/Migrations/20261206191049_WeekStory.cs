using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForeverSky.Data.Migrations
{
    /// <inheritdoc />
    public partial class WeekStory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Beat",
                table: "social_posts",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Picture",
                table: "social_posts",
                type: "character varying(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Story",
                table: "social_posts",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Beat",
                table: "social_posts");

            migrationBuilder.DropColumn(
                name: "Picture",
                table: "social_posts");

            migrationBuilder.DropColumn(
                name: "Story",
                table: "social_posts");
        }
    }
}
