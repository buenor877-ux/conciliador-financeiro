"""Normalização de descrições para comparar textos de origens diferentes.

Exemplo: "PIX REC MARIA S 123.456.789-00" e "Recebimento cliente Maria Silva - NF 120"
viram "MARIA S" e "MARIA SILVA", que o rapidfuzz consegue comparar.
"""

import re
import unicodedata

# Palavras que aparecem em quase toda descrição e não ajudam a identificar o par.
PALAVRAS_DE_RUIDO = frozenset(
    {
        "PIX", "TED", "DOC", "TEV", "REC", "RECEB", "RECEBIDO", "RECEBIDA", "RECEBIMENTO",
        "ENV", "ENVIADO", "ENVIADA", "PAG", "PGTO", "PAGAMENTO", "PAGTO", "TRANSF",
        "TRANSFERENCIA", "CLIENTE", "FORNECEDOR", "NF", "NFE", "DE", "DA", "DO", "PARA",
        "A", "O", "E", "REF", "BOLETO", "DEB", "CRED", "AUT", "CONTA",
    }
)  # fmt: skip


def normalizar(descricao: str) -> str:
    """Maiúsculas, sem acento, sem número, sem pontuação e sem palavras de ruído."""
    sem_acento = unicodedata.normalize("NFKD", descricao).encode("ascii", "ignore").decode()
    so_letras = re.sub(r"[^A-Za-z ]+", " ", sem_acento).upper()
    palavras = [p for p in so_letras.split() if p not in PALAVRAS_DE_RUIDO]
    return " ".join(palavras)
