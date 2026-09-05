using System;
using System.IO;
using System.Text;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace CQC.Settings
{
    [XmlRoot("Settings")]
    public sealed class SettingsDocument<T>
    {
        public int Version;
        public T Values;
    }

    public static class SettingsSerializer
    {
        public static string Serialize<T>(T values, int version)
        {
            var document = new SettingsDocument<T> { Version = version, Values = values };
            var serializer = new XmlSerializer(typeof(SettingsDocument<T>));
            using (var writer = new Utf8StringWriter())
            {
                serializer.Serialize(writer, document);
                return writer.ToString();
            }
        }

        public static T Deserialize<T>(string xml, T defaults, int targetVersion)
        {
            if (string.IsNullOrWhiteSpace(xml))
            {
                return defaults;
            }

            var source = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
            var defaultDocument = XDocument.Parse(Serialize(defaults, targetVersion));
            MergeMissingElements(source.Root, defaultDocument.Root);
            source.Root.Element("Version").Value = targetVersion.ToString();

            var serializer = new XmlSerializer(typeof(SettingsDocument<T>));
            using (var reader = source.CreateReader())
            {
                return ((SettingsDocument<T>)serializer.Deserialize(reader)).Values;
            }
        }

        private static void MergeMissingElements(XElement destination, XElement defaults)
        {
            foreach (var defaultChild in defaults.Elements())
            {
                var destinationChild = destination.Element(defaultChild.Name);
                if (destinationChild == null)
                {
                    destination.Add(new XElement(defaultChild));
                    continue;
                }

                if (defaultChild.HasElements && destinationChild.HasElements)
                {
                    MergeMissingElements(destinationChild, defaultChild);
                }
            }
        }

        private sealed class Utf8StringWriter : StringWriter
        {
            public override Encoding Encoding => Encoding.UTF8;
        }
    }
}
