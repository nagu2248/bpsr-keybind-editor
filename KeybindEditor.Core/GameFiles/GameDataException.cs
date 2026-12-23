namespace KeybindEditor.Core.GameFiles;

/// <summary>ゲームのファイルを読めなかった理由。</summary>
public sealed class GameDataException(string message) : Exception(message);
