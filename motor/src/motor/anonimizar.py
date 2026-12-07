"""Esconde os dados pessoais dos textos antes de saírem do sistema (PrivaIA, ADR 0028)."""

from functools import lru_cache

from privaia_nucleo import Mascarador
from privaia_nucleo.nomes import carregar_modelo


@lru_cache(maxsize=1)
def _modelo():
    """O modelo do spaCy é carregado só no 1º uso: leva alguns segundos e ocupa memória."""
    return carregar_modelo()


def novo_mascarador() -> Mascarador:
    """Um mascarador por pedido: as etiquetas de um não se misturam com as de outro."""
    return Mascarador(_modelo())
