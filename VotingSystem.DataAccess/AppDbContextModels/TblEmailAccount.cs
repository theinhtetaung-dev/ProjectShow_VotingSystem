using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace VotingSystem.DataAccess.AppDbContextModels;

[Table("Tbl_Email_Account")]
[Index("IsActive", "DeleteFlag", "PriorityOrder", "Id", Name = "IX_Tbl_Email_Account_ActiveSelection")]
public partial class TblEmailAccount
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("email_address")]
    [StringLength(255)]
    public string EmailAddress { get; set; } = null!;

    [Column("display_name")]
    [StringLength(150)]
    public string? DisplayName { get; set; }

    [Column("encrypted_app_password")]
    [StringLength(2000)]
    public string EncryptedAppPassword { get; set; } = null!;

    [Column("priority_order")]
    public int PriorityOrder { get; set; }

    [Column("is_active")]
    public bool IsActive { get; set; }

    [Column("total_emails_sent")]
    public int TotalEmailsSent { get; set; }

    [Column("last_used_at")]
    public DateTime? LastUsedAt { get; set; }

    [Column("delete_flag")]
    public bool DeleteFlag { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    [Column("created_by")]
    public long? CreatedBy { get; set; }

    [Column("modified_at")]
    public DateTime? ModifiedAt { get; set; }

    [Column("modified_by")]
    public long? ModifiedBy { get; set; }

    [ForeignKey("CreatedBy")]
    [InverseProperty("TblEmailAccountCreatedByNavigations")]
    public virtual TblUser? CreatedByNavigation { get; set; }

    [ForeignKey("ModifiedBy")]
    [InverseProperty("TblEmailAccountModifiedByNavigations")]
    public virtual TblUser? ModifiedByNavigation { get; set; }

    [InverseProperty("LastSelectedAccount")]
    public virtual ICollection<TblEmailRoundRobinState> TblEmailRoundRobinStates { get; set; } = new List<TblEmailRoundRobinState>();
}
