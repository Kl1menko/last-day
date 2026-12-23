using Front.Core;
using Terrain = Front.Core.Terrain;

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
                case OrderType.Fire: return unit == UnitType.Howitzer ? "Удар" : "Постріл";
                case OrderType.Ambush: return "Засідка";
                default: return "Розвідка";
            }
        }

        public static string Explain(OrderType type, UnitType unit)
        {
            switch (type)
            {
                case OrderType.Move: return "Переїхати в клітинку";
                case OrderType.Fire: return unit == UnitType.Howitzer ? "Снаряд по клітинці" : "Стріляти після руху всіх";
                case OrderType.Ambush: return "Стояти й чекати ворога";
                default: return "Прилетіти й підсвітити";
            }
        }

        public static string Name(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Hill: return "Висота";
                case Terrain.Forest: return "Ліс";
                case Terrain.City: return "Місто";
                case Terrain.Ruins: return "Руїни";
                case Terrain.River: return "Річка";
                case Terrain.Bridge: return "Міст";
                case Terrain.Road: return "Дорога";
                default: return "Поле";
            }
        }

        public static string Explain(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Hill: return "+2 до огляду, танк стріляє поверх лісу";
                case Terrain.Forest: return "Ховає піхоту, зупиняє прямий постріл. Танк не проїде";
                case Terrain.City: return "Захищає піхоту від одного влучання. Танк тут вразливий";
                case Terrain.Ruins: return "Захисту вже не дає";
                case Terrain.River: return "Прохідна лише мостом";
                case Terrain.Bridge: return "Переправа. Для техніки рахується як дорога";
                case Terrain.Road: return "+1 клітинка руху техніці, якщо весь шлях дорогою";
                default: return "Відкрита місцевість без захисту";
            }
        }

        public static string Name(TurnStep step)
        {
            switch (step)
            {
                case TurnStep.SmokeAndEw: return "Дим і РЕБ";
                case TurnStep.Recon: return "Розвідка";
                case TurnStep.Movement: return "Рух";
                case TurnStep.DirectFire: return "Постріли";
                default: return "Артилерія";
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
                case OrderError.TooManyOrders: return $"Уже віддано {Rules.OrdersPerTurn} накази. Щоб додати новий, скасуйте один";
                case OrderError.UnitPinned: return "Піхота притиснута вогнем і цього ходу не рухається";
                case OrderError.AllyInTheWay: return "На шляху або в цій клітинці буде свій юніт";
                case OrderError.OutOfReach: return "Туди не дістати";
                default: return "Цей наказ недоступний";
            }
        }
    }
}
