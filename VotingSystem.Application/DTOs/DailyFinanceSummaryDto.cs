using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class DailyFinanceSummaryDto
    {
        public DateTime Date { get; set; }
        public Guid? OperatorUserId { get; set; }
        public int TotalTokensIssued { get; set; }
        public int TotalVotesIssued { get; set; }
        public decimal TotalRevenue { get; set; }
    }
}
