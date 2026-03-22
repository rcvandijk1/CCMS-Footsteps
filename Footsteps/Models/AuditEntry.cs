using System;

namespace Footsteps.Models
{
    public class AuditEntry
    {
        public string ObjectName { get; set; }
        public string ObjectType { get; set; }
        public string DatabaseName { get; set; }
        public string SchemaName { get; set; }
        public string ChangedBy { get; set; }
        public DateTime Timestamp { get; set; }
        public string ObjectText { get; set; }

        public string TimestampDisplay => Timestamp.ToString("yyyy-MM-dd  HH:mm:ss");

        public string DisplayLabel => $"{TimestampDisplay}   {ChangedBy}   {ObjectType}";
    }
}
