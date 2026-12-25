using Unity.Scripting.LifecycleManagement;

namespace Front.Game
{
    /// <summary>Words about war for the loading screen. Only ones with a known source, given beside them.</summary>
    [NoAutoStaticsCleanup]
    public static class Quotes
    {
        public readonly struct Quote
        {
            public readonly string Text, Author, Source;

            public Quote(string text, string author, string source)
            {
                Text = text;
                Author = author;
                Source = source;
            }
        }

        public static int Count => All.Length;

        public static Quote At(int index) => All[index];

        private static readonly Quote[] All =
        {
            new Quote("Борітеся — поборете!", "Тарас Шевченко", "«Кавказ», 1845"),
            new Quote("Лиш боротись — значить жить.", "Іван Франко", "«Vivere memento!», 1883"),
            new Quote("Війна — це шлях обману.", "Сунь-цзи", "«Мистецтво війни», розділ I"),
            new Quote("Знаєш ворога і знаєш себе — не бійся й сотні битв.", "Сунь-цзи", "«Мистецтво війни», розділ III"),
            new Quote("На війні все дуже просто, але найпростіше — важке.", "Карл фон Клаузевіц", "«Про війну», книга I, розділ 7"),
            new Quote("Жоден план операції не сягає з певністю далі першої зустрічі з головними силами ворога.", "Гельмут фон Мольтке", "«Про стратегію», 1871"),
            new Quote("Плани нічого не варті, але планування — це все.", "Двайт Ейзенгавер", "промова 1957 року"),
            new Quote("Хто прагне миру, хай готується до війни.", "Вегецій", "«Короткий виклад військової справи», книга III"),
        };
    }
}
