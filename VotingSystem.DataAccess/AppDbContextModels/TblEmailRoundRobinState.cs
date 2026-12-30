using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace VotingSystem.DataAccess.AppDbContextModels;

[Table("Tbl_Email_Round_Robin_State")]
public partial class TblEmailRoundRobinState
{
    [Key]
    [Column("id")]
    public int Id { get; set; }

    [Column("last_selected_account_id")]
    public long? LastSelectedAccountId { get; set; }

    [Column("last_selected_order")]
    public int? LastSelectedOrder { get; set; }

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    [ForeignKey("LastSelectedAccountId")]
    [InverseProperty("TblEmailRoundRobinStates")]
    public virtual TblEmailAccount? LastSelectedAccount { get; set; }
}
