using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocuMindAI.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddConversationDocumentSelection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "UseAllDocuments",
                table: "ChatConversations",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "ConversationDocuments",
                columns: table => new
                {
                    ConversationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DocumentId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversationDocuments", x => new { x.ConversationId, x.DocumentId });
                    table.ForeignKey(
                        name: "FK_ConversationDocuments_ChatConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "ChatConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConversationDocuments_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationDocuments_DocumentId",
                table: "ConversationDocuments",
                column: "DocumentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConversationDocuments");

            migrationBuilder.DropColumn(
                name: "UseAllDocuments",
                table: "ChatConversations");
        }
    }
}
