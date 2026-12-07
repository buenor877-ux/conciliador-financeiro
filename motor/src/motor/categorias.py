"""Sugestão de categoria a partir das correções já feitas pela pessoa (RF10, ADR 0025).

É um "vizinho mais próximo": cada descrição vira um vetor TF-IDF de pedaços de palavras
(scikit-learn) e a linha recebe a categoria das correções mais parecidas com ela.
Se nenhuma correção for parecida o bastante, a linha fica sem sugestão (não chuta).

Nada é guardado: o treino é feito na hora, só com os exemplos que a API manda
(as correções daquela empresa).
"""

import re
import unicodedata
from collections import defaultdict
from dataclasses import dataclass

import numpy as np
from scipy.sparse import csr_matrix
from sklearn.feature_extraction.text import TfidfVectorizer

SIMILARIDADE_MINIMA = 0.5  # 0 a 1 (cosseno entre os vetores)
VIZINHOS = 5  # quantas correções parecidas votam
LOTE = 2_000  # linhas comparadas de cada vez, para não estourar a memória


@dataclass(frozen=True)
class Exemplo:
    descricao: str
    entrada: bool  # True = dinheiro entrando
    categoria: str


@dataclass(frozen=True)
class LinhaSemCategoria:
    id: str
    descricao: str
    entrada: bool


@dataclass(frozen=True)
class Sugestao:
    id: str
    categoria: str
    confianca: float  # 0 a 100


def preparar(descricao: str) -> str:
    """Maiúsculas, sem acento, sem número e sem pontuação.

    Palavras comuns ("PIX", "PAGTO") ficam: o TF-IDF já dá pouco peso ao que se repete muito.
    """
    sem_acento = unicodedata.normalize("NFKD", descricao).encode("ascii", "ignore").decode()
    return " ".join(re.sub(r"[^A-Za-z]+", " ", sem_acento).upper().split())


def sugerir(exemplos: list[Exemplo], linhas: list[LinhaSemCategoria]) -> list[Sugestao]:
    """Uma sugestão para cada linha parecida com alguma correção do mesmo sentido."""
    corrigidos = [(preparar(e.descricao), e.entrada, e.categoria) for e in exemplos]
    corrigidos = [c for c in corrigidos if c[0]]

    # Descrições repetidas são comparadas uma vez só.
    ids_por_texto: dict[tuple[str, bool], list[str]] = defaultdict(list)
    for linha in linhas:
        texto = preparar(linha.descricao)
        if texto:
            ids_por_texto[(texto, linha.entrada)].append(linha.id)

    if not corrigidos or not ids_por_texto:
        return []

    vetorizador = TfidfVectorizer(analyzer="char_wb", ngram_range=(3, 5), dtype=np.float32)
    vetorizador.fit([c[0] for c in corrigidos] + [texto for texto, _ in ids_por_texto])

    sugestoes: list[Sugestao] = []
    # Entrada só aprende com entrada, saída só com saída.
    for entrada in (True, False):
        base = [
            (texto, categoria) for texto, sentido, categoria in corrigidos if sentido is entrada
        ]
        alvos = [texto for texto, sentido in ids_por_texto if sentido is entrada]
        if not base or not alvos:
            continue

        categorias = [categoria for _, categoria in base]
        matriz_base = vetorizador.transform([texto for texto, _ in base]).T
        for inicio in range(0, len(alvos), LOTE):
            lote = alvos[inicio : inicio + LOTE]
            semelhancas = csr_matrix(vetorizador.transform(lote) @ matriz_base)
            for numero, texto in enumerate(lote):
                voto = _votar(semelhancas, numero, categorias)
                if voto:
                    categoria, confianca = voto
                    sugestoes.extend(
                        Sugestao(identificador, categoria, confianca)
                        for identificador in ids_por_texto[(texto, entrada)]
                    )
    return sugestoes


def _votar(semelhancas: csr_matrix, linha: int, categorias: list[str]) -> tuple[str, float] | None:
    """Os vizinhos parecidos votam com peso igual à semelhança."""
    inicio, fim = semelhancas.indptr[linha], semelhancas.indptr[linha + 1]
    valores = semelhancas.data[inicio:fim]
    colunas = semelhancas.indices[inicio:fim]
    # Folga de arredondamento: textos iguais dão 0,9999999.
    perto = valores >= SIMILARIDADE_MINIMA - 1e-6
    if not perto.any():
        return None

    vizinhos = sorted(
        zip(valores[perto].tolist(), colunas[perto].tolist(), strict=True), reverse=True
    )[:VIZINHOS]
    soma: dict[str, float] = defaultdict(float)
    maior: dict[str, float] = defaultdict(float)
    for semelhanca, coluna in vizinhos:
        categoria = categorias[coluna]
        soma[categoria] += semelhanca
        maior[categoria] = max(maior[categoria], semelhanca)
    escolhida = max(soma, key=lambda c: (soma[c], maior[c], c))
    return escolhida, round(min(maior[escolhida], 1.0) * 100, 1)
