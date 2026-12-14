using UnityEngine;

namespace CmdMapper
{
    public static class MouseButton
    {
        public const int MOUSE_LEFT = 0;
        public const int MOUSE_RIGHT = 1;
        public const int MOUSE_WHEEL_CLICK = 2;
        public const string MOUSE_X_AXIS = "Mouse X";
        public const string MOUSE_Y_AXIS = "Mouse Y";
        public const string MOUSE_WHEEL_AXIS = "Mouse ScrollWheel";
    }

    public enum ScreenSide
    {
        None = 0,  // Mouse / None
        Left = 1,
        Right = 2,
        Top = 3,
        Bottom = 4,
        Center = 5
    }
}
