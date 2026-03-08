using System;
using System.Collections.Generic;

namespace ARMuseum.Model
{
    // Plain data container for one exhibit — matches the JSON the server sends back
    [Serializable]
    public class ExhibitData
    {
        public string targetId;      // unique ID that links to the AR marker
        public string title;
        public string introduction;
        public List<string> images;  // list of image URLs
        public string updatedAt;     // server timestamp, used to detect new versions
    }
}
