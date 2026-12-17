using System;

namespace ker.Models
{
    public partial class doc_document
    {
        public long id { get; set; }
        public byte[] content { get; set; }
        public string url { get; set; }
    }
}