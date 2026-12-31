namespace CityCli;

/// <summary>What is worse in a review stands above the rest.</summary>
enum Bad { Repeats, Dull, Shape, Draws, Hit, NotArrived, Models, Mistake }

/// <summary>Something that review tells on top. Text: with its line of the plan. By: among those of one kind, the most first.</summary>
readonly record struct Flaw(Bad Kind, string Text, double By = 0);
