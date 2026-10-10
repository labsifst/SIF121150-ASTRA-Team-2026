using System;
using System.Collections.Generic;
using ASTRA.Models;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ASTRA.Migrations
{
    /// <inheritdoc />
    public partial class AddNodinFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NodinNumber",
                table: "reservations",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NodinPath",
                table: "reservations",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NodinNumber",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "NodinPath",
                table: "reservations");
        }
    }
}
