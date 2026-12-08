namespace Conciliador.Api.Motor;

/// <summary>O motor recusou o arquivo (formato inválido ou grande demais). Vira HTTP 422.</summary>
public sealed class ArquivoRecusadoException(string detalhe) : Exception(detalhe);

/// <summary>O motor está fora do ar ou respondeu com erro inesperado. Vira HTTP 503.</summary>
public sealed class MotorIndisponivelException(string mensagem, Exception? causa = null)
    : Exception(mensagem, causa);

/// <summary>O assistente com IA não respondeu ou não foi configurado. Vira HTTP 503.</summary>
public sealed class AssistenteIndisponivelException(string mensagem) : Exception(mensagem);
