using System;
using System.Collections.Generic;
using System.Text;

namespace VotingSystem.Application.DTOs
{
    public class EmailSettings
    {
        public string Provider { get; set; } = "Gmail";
        public string FromName { get; set; } = "RRPL";
        public string FromEmail { get; set; } = "";
        public GmailSettings Gmail { get; set; } = new();
    }

    public class GmailSettings
    {
        public string AppPassword { get; set; } = "";
    }
}
