using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace VotingSystem.DataAccess.AppDbContextModels;

[Table("Tbl_Refresh_Token")]
[Index("UserId", "ExpiresAt", "RevokedAt", Name = "IX_Tbl_Refresh_Token_ActiveLookup")]
[Index("TokenFamilyId", Name = "IX_Tbl_Refresh_Token_FamilyId")]
[Index("UserId", Name = "IX_Tbl_Refresh_Token_UserId")]
[Index("TokenHash", Name = "UQ_Tbl_Refresh_Token_Hash", IsUnique = true)]
public partial class TblRefreshToken
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("user_id")]
    public long UserId { get; set; }

    [Column("token_hash")]
    [StringLength(64)]
    [Unicode(false)]
    public string TokenHash { get; set; } = null!;

    [Column("token_family_id")]
    public Guid TokenFamilyId { get; set; }

    [Column("expires_at")]
    public DateTime ExpiresAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    [Column("last_used_at")]
    public DateTime? LastUsedAt { get; set; }

    [Column("revoked_at")]
    public DateTime? RevokedAt { get; set; }

    [Column("replaced_by_token_id")]
    public long? ReplacedByTokenId { get; set; }

    [Column("created_by_ip")]
    [StringLength(45)]
    public string? CreatedByIp { get; set; }

    [Column("revoked_by_ip")]
    [StringLength(45)]
    public string? RevokedByIp { get; set; }

    [Column("device_name")]
    [StringLength(200)]
    public string? DeviceName { get; set; }

    [Column("revocation_reason")]
    [StringLength(255)]
    public string? RevocationReason { get; set; }

    [InverseProperty("ReplacedByToken")]
    public virtual ICollection<TblRefreshToken> InverseReplacedByToken { get; set; } = new List<TblRefreshToken>();

    [ForeignKey("ReplacedByTokenId")]
    [InverseProperty("InverseReplacedByToken")]
    public virtual TblRefreshToken? ReplacedByToken { get; set; }

    [ForeignKey("UserId")]
    [InverseProperty("TblRefreshTokens")]
    public virtual TblUser User { get; set; } = null!;
}
