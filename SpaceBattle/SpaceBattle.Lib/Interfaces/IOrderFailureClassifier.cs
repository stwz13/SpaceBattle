namespace SpaceBattle.Lib;

public interface IOrderFailureClassifier
{
    OrderFailure? Classify(Exception error);
}
