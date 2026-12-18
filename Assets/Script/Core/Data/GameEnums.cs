
public enum BlockColor
{
    None = 0,
    Red = 1,
    Blue = 2,
    Green = 3,
    Yellow = 4,
    Purple = 5,
    Orange = 6,
    Pink = 7,
    White = 8,
    Magenta = 9
}

public enum GridEdge
{
    Top = 0,
    Bottom = 1,
    Left = 2,
    Right = 3
}

public enum MoveDirection
{
    Up = 0,
    Down = 1,
    Left = 2,
    Right = 3
}

public enum GameStatus
{
    Playing = 0,
    Won = 1,
    Lost = 2
}

public enum MoveFailureReason
{
    None = 0,
    GameAlreadyEnded = 1,
    BlockNotFound = 2,
    ZeroSteps = 3,
    BlockedByWall = 4,
    BlockedByBlock = 5,
    WrongExitColor = 6,
    ExitTooSmall = 7,
    BlockedByLock = 8
}
