using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ForeverSky.Data.Migrations
{
    /// <inheritdoc />
    public partial class ForeverSkySocial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LinkedInText",
                table: "social_post_versions");

            migrationBuilder.RenameColumn(
                name: "FromElla",
                table: "social_ideas",
                newName: "FromSky");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "studio_facts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Studio");

            migrationBuilder.AddColumn<string>(
                name: "Consent",
                table: "social_photos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.InsertData(
                table: "studio_facts",
                columns: new[] { "Id", "Category", "Text", "Title", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a01"), "Studio", "Forever Sky is a permanent jewelry studio in Delray Beach, Florida. Pieces: bracelet, anklet, necklace, ring and hand chain, cut to fit and welded closed.", "About Forever Sky", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a02"), "Studio", "Instagram @foreversky_pj: 14 followers and 1 post so far. Facebook Page: Forever Sky Permanent Jewelry. TikTok is connected too.", "Social accounts", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a03"), "Metals", "Two metal tiers: Silver and Gold-filled.", "Metals", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a04"), "Prices", "Silver: Bracelet $75, Anklet $95, Ring $50, Necklace $130, Hand chain $140.", "Silver tier prices", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a05"), "Prices", "Gold-filled: Bracelet $85, Anklet $125, Ring $60, Necklace $140, Hand chain $150.", "Gold-filled tier prices", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a06"), "Chains", "Standard lengths: Bracelet 7 in, Anklet 10 in, Necklace 16 in, Hand chain 8.5 in, Ring 2.5 in. Every piece is cut to fit.", "Standard lengths", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a07"), "Chains", "Alissa is a Silver tier chain.", "Alissa", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a08"), "Aftercare", "Rinse with water. Clean often with a soft toothbrush and a little dish soap, then pat dry. Keep harsh chemicals away, and limit long pool time, lotion and perfume on the chain.", "Everyday care", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a09"), "Aftercare", "To take a piece off, cut the small jump ring with household scissors or a nail clipper.", "Taking it off", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a10"), "Examples", "A carousel that answers a common worry in plain words: how the weld works, that it takes about a minute, and that a trained artist uses a quality welder and quality chain. Topic and style only; never promise it is safe for everyone.", "Topic: is permanent jewelry safe?", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a11"), "Examples", "A carousel for hosts: guests pick a chain and get it welded on in real time, so the night feels personal and memorable. Short, warm lines, one idea per slide, ends with an invitation to book.", "Topic: why book permanent jewelry for your party", new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a01"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a02"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a03"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a04"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a05"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a06"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a07"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a08"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a09"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a10"));

            migrationBuilder.DeleteData(
                table: "studio_facts",
                keyColumn: "Id",
                keyValue: new Guid("5b1c3f0e-6a1d-4c39-9d0e-0f6a3c1b2a11"));

            migrationBuilder.DropColumn(
                name: "Category",
                table: "studio_facts");

            migrationBuilder.DropColumn(
                name: "Consent",
                table: "social_photos");

            migrationBuilder.RenameColumn(
                name: "FromSky",
                table: "social_ideas",
                newName: "FromElla");

            migrationBuilder.AddColumn<string>(
                name: "LinkedInText",
                table: "social_post_versions",
                type: "character varying(3000)",
                maxLength: 3000,
                nullable: true);
        }
    }
}
