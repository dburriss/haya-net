namespace Shop.Billing.FraudModel;

public static class ModelMethods
{
    public const string Service = "billing.FraudModel";
    public const string Predict = Service + "/Predict";
    public const string Describe = Service + "/Describe";
}

public record ModelCall(string Method, PredictRequest? Request, string Caller);

public record ModelReply(int StatusCode, PredictReply? Prediction, string? Detail);

public static class ModelEndpoints
{
    public static async Task<ModelReply> Dispatch(FraudModel model, ModelCall call, FeatureSchema schema)
    {
        switch (call.Method)
        {
            case ModelMethods.Predict when call.Request is not null:
                var problem = schema.Check(call.Request.Features);
                if (problem is not null) return new ModelReply(3, null, problem);
                return new ModelReply(0, await model.Predict(call.Request), null);

            case ModelMethods.Describe:
                return new ModelReply(0, null, string.Join(",", schema.Known.OrderBy(k => k)));

            default:
                return new ModelReply(12, null, $"unknown method {call.Method}");
        }
    }
}
