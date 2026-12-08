namespace Domain.Learning.ValueObjects;

// How a decision point is judged. Each kind has its own evaluator (Rules/).
public enum DecisionKind
{
    SingleChoice = 0,     // exactly one right option
    MultipleChoice = 1,   // pick every right option and nothing else
    OrderedSteps = 2,     // put the steps in the right order
    Identification = 3    // pick out the items that match; partial credit
}
