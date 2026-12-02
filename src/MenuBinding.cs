using System;
using System.Reflection;

namespace CustomStartPresets
{
    // KSP 1.12 exposes dialog lifecycle events but keeps its edited parameters private.
    // Validate this small integration boundary before attaching any controls.
    public sealed class MenuBinding
    {
        private readonly DifficultyOptionsMenu menu;
        private readonly FieldInfo parameters;
        public bool IsNewGame { get; }
        public string Mode { get; }

        public MenuBinding(DifficultyOptionsMenu menu)
        {
            this.menu = menu;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            parameters = Require("gPars", typeof(GameParameters), flags);
            var mode = Require("gameMode", typeof(Game.Modes), flags);
            var newGame = Require("isNewGame", typeof(bool), flags);
            Mode = mode.GetValue(menu).ToString();
            IsNewGame = (bool)newGame.GetValue(menu);
        }

        public GameParameters Parameters
        {
            get => (GameParameters)parameters.GetValue(menu);
            set => parameters.SetValue(menu, value);
        }

        private static FieldInfo Require(string name, Type type, BindingFlags flags)
        {
            var field = typeof(DifficultyOptionsMenu).GetField(name, flags);
            if (field == null || field.FieldType != type) throw new NotSupportedException("Unsupported KSP difficulty dialog: " + name);
            return field;
        }
    }
}
