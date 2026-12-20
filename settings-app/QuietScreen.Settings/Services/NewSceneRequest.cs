namespace QuietScreenSettings.Services
{
    internal sealed class NewSceneRequest
    {
        internal NewSceneRequest(string type, string name)
        {
            Type = type;
            Name = name;
        }

        internal string Type { get; private set; }

        internal string Name { get; private set; }
    }
}
