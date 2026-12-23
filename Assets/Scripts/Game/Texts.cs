using Front.Core;

namespace Front.Game
{
    public static class Texts
    {
        public static string Name(UnitType type)
        {
            switch (type)
            {
                case UnitType.Infantry: return "Піхота";
                case UnitType.Tank: return "Танк";
                case UnitType.Howitzer: return "Гаубиця";
                case UnitType.Drone: return "Дрон";
                default: return "КП";
            }
        }

        public static string Name(Side side) => side == Side.A ? "Бурштинові" : "Сині";

        public static string Name(OrderType type, UnitType unit)
        {
            switch (type)
            {
                case OrderType.Move: return "Рух";
                case OrderType.Fire: return unit == UnitType.Howitzer ? "Удар по клітинці" : "Постріл";
                case OrderType.Ambush: return "Засідка";
                default: return "Летіти й підсвітити";
            }
        }

        public static string Name(TurnStep step)
        {
            switch (step)
            {
                case TurnStep.SmokeAndEw: return "1. Дим і РЕБ";
                case TurnStep.Recon: return "2. Розвідка";
                case TurnStep.Movement: return "3. Рух";
                case TurnStep.DirectFire: return "4. Постріли";
                default: return "5. Артилерія";
            }
        }

        public static string Name(Cell cell) => $"{(char)('A' + cell.X)}{cell.Y + 1}";

        public static string Hint(UnitType type)
        {
            switch (type)
            {
                case UnitType.Infantry: return "1 клітинка в будь-який бік, бʼє сусідні клітинки";
                case UnitType.Tank: return "До 4 клітинок по прямій, стріляє до першої перешкоди";
                case UnitType.Howitzer: return "1 клітинка або удар на 4–7 клітинок. Снаряд летить хід, а в підсвічену клітинку падає одразу";
                case UnitType.Drone: return "До 6 клітинок. Підсвічує клітинку, на яку прилетів";
                default: return "Переїзд на 1 клітинку. У хід переїзду його бачить ворог";
            }
        }

        public static string Explain(OrderError error)
        {
            switch (error)
            {
                case OrderError.TooManyOrders: return $"Уже віддано {Rules.OrdersPerTurn} накази. Скасуйте один правим кліком";
                case OrderError.UnitPinned: return "Піхота притиснута вогнем і цього ходу не рухається";
                case OrderError.AllyInTheWay: return "На шляху або в цій клітинці буде свій юніт";
                case OrderError.OutOfReach: return "Туди не дістати";
                default: return "Цей наказ недоступний";
            }
        }
    }
}
