namespace DmxBox.Server.Api;

/// <summary>
/// The answer of GET /api/alive: whether time passes on the desk, and where its guard answers on this PC (see
/// <see cref="DeskGuard"/>), for the page's window of a desk program that does not answer; null without one.
/// </summary>
/// <param name="Alive">True while the desk's clock goes round.</param>
/// <param name="Guard">The guard's port on 127.0.0.1 and the token of its keys; null while there is none.</param>
internal sealed record AliveAnswer(bool Alive, GuardAddress? Guard);

/// <summary>Where the guard of the desk program answers on this PC (127.0.0.1), and the token of Keep waiting and Restart now.</summary>
/// <param name="Port">Its port.</param>
/// <param name="Token">The token its keys need.</param>
internal sealed record GuardAddress(int Port, string Token);
