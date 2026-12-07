using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace ContinuousDeliveryMainProgram.MSBuild;

/// <summary>Reads and writes MSBuild XML while preserving the SDK or legacy project's namespace.</summary>
public sealed class MsBuildProjectFile
{
    public MsBuildProject Project { get; }
    private readonly string xmlNamespace;

    private MsBuildProjectFile(MsBuildProject project, string xmlNamespace)
    {
        Project = project;
        this.xmlNamespace = xmlNamespace;
    }

    public static MsBuildProjectFile Load(string path)
    {
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        reader.MoveToContent();
        var xmlNamespace = reader.NamespaceURI;
        var serializer = new XmlSerializer(typeof(MsBuildProject), xmlNamespace);
        var project = serializer.Deserialize(reader) as MsBuildProject
            ?? throw new InvalidDataException("Invalid MSBuild project.");
        return new MsBuildProjectFile(project, xmlNamespace);
    }

    public void Save(string path)
    {
        var serializer = new XmlSerializer(typeof(MsBuildProject), xmlNamespace);
        var namespaces = new XmlSerializerNamespaces();
        namespaces.Add("", xmlNamespace);
        // Finish serialization before writing to avoid truncating the project on failure.
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings
        {
            Indent = true,
            Encoding = new UTF8Encoding(false),
            CloseOutput = false
        }))
            serializer.Serialize(writer, Project, namespaces);
        File.WriteAllBytes(path, buffer.ToArray());
    }
    public static MsBuildProjectFile Create() => new(new MsBuildProject(), "");
}

