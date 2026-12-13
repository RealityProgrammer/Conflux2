using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conflux.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261202132212_MediaItemsNullableContentType : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "ContentType",
            table: "MediaItems",
            type: "character varying(24)",
            maxLength: 24,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(24)",
            oldMaxLength: 24);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "ContentType",
            table: "MediaItems",
            type: "character varying(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(24)",
            oldMaxLength: 24,
            oldNullable: true);
    }
}
