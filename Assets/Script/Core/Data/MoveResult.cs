
public struct MoveResult
{
    public bool IsValid { get; set; }
    public MoveFailureReason FailureReason { get; set; }

    public int BlockId { get; set; }
    public MoveDirection Direction { get; set; }
    public int StepsMoved { get; set; }

    public int FromX { get; set; }
    public int FromY { get; set; }
    public int ToX { get; set; }
    public int ToY { get; set; }

    public bool ExitedBoard { get; set; }
    public int ExitId { get; set; }

    public GameStatus ResultingStatus { get; set; }

    public static MoveResult Invalid(int blockId,
                                    MoveDirection direction,
                                    MoveFailureReason reason,
                                    GameStatus currentStatus = GameStatus.Playing)
    {
        return new MoveResult
        {
            IsValid = false,
            FailureReason = reason,
            BlockId = blockId,
            Direction = direction,
            StepsMoved = 0,
            ExitedBoard = false,
            ExitId = -1,
            ResultingStatus = currentStatus
        };
    }

    public static MoveResult Success(
        int blockId,
        MoveDirection direction,
        int stepsMoved,
        int fromX,
        int fromY,
        int toX,
        int toY,
        GameStatus resultingStatus,
        bool exitedBoard = false,
        int exitId = -1)
    {
        return new MoveResult
        {
            IsValid = true,
            FailureReason = MoveFailureReason.None,
            BlockId = blockId,
            Direction = direction,
            StepsMoved = stepsMoved,
            FromX = fromX,
            FromY = fromY,
            ToX = toX,
            ToY = toY,
            ExitedBoard = exitedBoard,
            ExitId = exitId,
            ResultingStatus = resultingStatus
        };
    }
}
