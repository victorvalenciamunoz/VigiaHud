namespace VigiaHud.Core.Bot;

/// <summary>What the owner can ask for (PLAN.md, phases 2 and 3).</summary>
public enum BotCommand
{
    /// <summary><c>/foto</c>: a picture of the room now.</summary>
    Photo,

    /// <summary><c>/estado</c>: battery, charger, temperature, time running, last daily heartbeat.</summary>
    Status,

    /// <summary><c>/ayuda</c> (and <c>/start</c>, which Telegram sends when the chat is opened): the list of commands.</summary>
    Help,

    /// <summary><c>/grabar</c>: record a test scene for the phase 3 judge, or stop one (DECISIONS 024).</summary>
    Record,

    /// <summary><c>/armar</c>: tell the owner about whoever is seen.</summary>
    Arm,

    /// <summary><c>/desarmar</c>: go on watching, but say nothing about whoever is seen.</summary>
    Disarm,

    /// <summary><c>/probar</c>: cross the room and hear whether the watch sees you from where it is (DECISIONS 036).</summary>
    Check,

    /// <summary>Any other text: answered with a short pointer to the help.</summary>
    Unknown,
}
