using System;
using System.Globalization;
using System.Threading;

namespace MouseNap
{
    /// The two languages of the window. Each text is written once, with both side by side.
    /// The log, the console tool and the words in config.ini stay in Portuguese.
    public static class Say
    {
        public const int Windows = 0, Portuguese = 1, EnglishOnly = 2; // [idioma] in config.ini
        static volatile bool english;

        public static bool English { get { return english; } }

        /// Call from the thread that draws: numbers and dates follow the language too.
        public static void Use(int language)
        {
            english = language == EnglishOnly || (language == Windows && CultureInfo.InstalledUICulture.TwoLetterISOLanguageName != "pt" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "pt");
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(english ? "en-US" : "pt-BR");
        }

        public static string It(string portuguese, string inEnglish) { return english ? inEnglish : portuguese; }

        public static string Day(DateTime d) { return english ? d.ToString("MMM d", CultureInfo.InvariantCulture) : d.ToString("dd/MM", CultureInfo.InvariantCulture); }
    }
}