using System;

namespace CQC.Settings
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class SettingsDefinitionAttribute : Attribute
    {
        public SettingsDefinitionAttribute(int version = 1)
        {
            Version = version;
        }

        public int Version { get; }
    }
}
