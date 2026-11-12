namespace Shop.Billing.FraudCheck;

public class FraudCheckException(string message, Exception? inner = null) : Exception(message, inner);

public class ModelUnavailableException(Exception inner) : FraudCheckException("Fraud model not reachable", inner);

public class InvalidBasketException(string basketId) : FraudCheckException($"Basket '{basketId}' cannot be scored");
