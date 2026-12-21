// ComboMaker - one key does the whole move; a few letters type the whole phrase.
// Copyright (C) 2026 Sara Drew (jadekitten)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU General Public License as published by the Free Software Foundation, either version 3 of the
// License, or (at your option) any later version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without
// even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU
// General Public License (LICENSE file) for more details, or <https://www.gnu.org/licenses/>.

namespace ComboMaker
{
    /// <summary>Phrases ComboMaker starts with, and the optional typo-fix folder.</summary>
    public static class Samples
    {
        public static PhraseFolder Starter()
        {
            var f = new PhraseFolder { Name = "My phrases" };
            void P(string a, string t, string d = "") => f.Phrases.Add(new Phrase { Abbreviation = a, Text = t, Description = d });
            P("btw", "by the way");
            P("omw", "on my way!");
            P("ty", "thank you");
            P(";date", "{date}", "Today's date");
            P(";time", "{time}", "The time now");
            P(";shrug", @"¯\_(ツ)_/¯", "Shrug");
            P(";sig", "Best wishes,\n{fill:Your name}", "Email sign-off (asks for your name)");
            P(";para", "{clipboard}", "Paste the clipboard as plain text");
            f.Phrases.Add(new Phrase { Abbreviation = ";aw", Kind = PhraseKind.Open, Text = "https://able-ware.com", Description = "Open the Able-Ware website" });
            return f;
        }

        /// <summary>Common English misspellings. They only fix whole words, after a space or punctuation.</summary>
        public static PhraseFolder Typos()
        {
            var f = new PhraseFolder { Name = "Common typos", Trigger = TriggerMode.AfterDelimiter };
            string[] pairs =
            {
                "teh", "the", "adn", "and", "nad", "and", "taht", "that", "thier", "their", "recieve", "receive", "recieved", "received",
                "beleive", "believe", "definately", "definitely", "seperate", "separate", "occured", "occurred", "occurence", "occurrence",
                "untill", "until", "wich", "which", "whcih", "which", "becuase", "because", "becasue", "because", "beacuse", "because",
                "freind", "friend", "freinds", "friends", "goverment", "government", "accomodate", "accommodate", "acheive", "achieve",
                "adress", "address", "agian", "again", "alot", "a lot", "allready", "already", "arguement", "argument", "basicly", "basically",
                "begining", "beginning", "calender", "calendar", "comming", "coming", "commited", "committed", "concious", "conscious",
                "embarass", "embarrass", "enviroment", "environment", "existance", "existence", "familar", "familiar", "finaly", "finally",
                "foriegn", "foreign", "fourty", "forty", "futher", "further", "gaurd", "guard", "happend", "happened", "harrass", "harass",
                "immediatly", "immediately", "independant", "independent", "knowlege", "knowledge", "liason", "liaison", "libary", "library",
                "lisence", "licence", "maintainance", "maintenance", "neccessary", "necessary", "necesary", "necessary", "noticable", "noticeable",
                "occassion", "occasion", "persue", "pursue", "posession", "possession", "prefered", "preferred", "probly", "probably",
                "publically", "publicly", "realy", "really", "reccomend", "recommend", "recomend", "recommend", "refered", "referred",
                "relevent", "relevant", "remeber", "remember", "rember", "remember", "resistence", "resistance", "responsability", "responsibility",
                "succesful", "successful", "sucessful", "successful", "supercede", "supersede", "suprise", "surprise", "tommorow", "tomorrow",
                "tomorow", "tomorrow", "truely", "truly", "unfortunatly", "unfortunately", "wierd", "weird", "writting", "writing",
                "youre", "you're", "dont", "don't", "doesnt", "doesn't", "didnt", "didn't", "isnt", "isn't",
                "wasnt", "wasn't", "shouldnt", "shouldn't", "couldnt", "couldn't", "wouldnt", "wouldn't", "hte", "the", "jsut", "just",
                "konw", "know", "waht", "what", "whta", "what", "wiht", "with", "tihs", "this", "thsi", "this", "ahve", "have", "yuo", "you",
                "abotu", "about", "aboutt", "about", "peopel", "people", "poeple", "people", "somthing", "something", "soemthing", "something",
            };
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                f.Phrases.Add(new Phrase { Abbreviation = pairs[i], Text = pairs[i + 1] });
            return f;
        }
    }
}
