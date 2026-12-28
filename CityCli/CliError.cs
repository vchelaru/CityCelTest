namespace CityCli;

/// <summary>A refusal or bad input: the message says what to change. It goes to stderr as it is, and the exit code is 2.</summary>
class CliError(string message) : Exception(message);
