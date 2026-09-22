/* Copyright (c) 2024 dr. ext (Vladimir Sigalkin) */

using System;

namespace extDebug.Menu
{
    public class DMInt32 : DMValue<int>
    {
        #region Public Methods

        public DMInt32(DMBranch parent, string path, Func<int> getter, Action<int> setter = null, int[] variants = null,
            int order = 0) : base(parent, path, getter, setter, variants, order)
        {
        }

        #endregion

        #region Public Vars

        public int Step = 1;

        public int ShiftStep = 10;

        public string Format = "0";

        #endregion

        #region Protected Methods

        protected override string ValueToString(int value)
        {
            return value.ToString(Format);
        }

        protected override int ValueIncrement(int value, bool isShift)
        {
            return value + (isShift ? ShiftStep : Step);
        }

        protected override int ValueDecrement(int value, bool isShift)
        {
            return value - (isShift ? ShiftStep : Step);
        }

        #endregion
    }
}