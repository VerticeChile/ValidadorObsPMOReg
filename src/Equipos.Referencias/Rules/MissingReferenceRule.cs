static class MissingReferenceRule
{
    public static Observation? Evaluate(RuleContext context) => context.Reference.RelativePath is null
        ? new("Sin planilla de referencia para la instalación", ObservationKind.MissingReference)
        : !context.Reference.FileExists
            ? new($"Planilla de referencia no encontrada: {context.Reference.RelativePath}", ObservationKind.MissingReference)
            : null;
}
