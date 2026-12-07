"""Deixa o Metabase pronto sem ninguém clicar em nada (ADR 0026).

Roda a cada "docker compose up" e pode repetir: o que já existe é mantido.
Cria o administrador, a conexão somente leitura e o painel por empresa, libera o painel
para aparecer dentro da tela e grava o número dele num arquivo que a API lê.
Usa só a biblioteca padrão do Python.
"""

import json
import os
import time
import urllib.error
import urllib.request
from pathlib import Path

NOME_DO_BANCO = "Conciliador (somente leitura)"
NOME_DO_PAINEL = "Painel da empresa"
PARAMETRO = "empresa"

# Todo gráfico filtra por empresa. Quem escolhe o valor é a API, dentro do link assinado.
GRAFICOS = [
    {
        "nome": "Entradas e saídas por mês",
        "tipo": "bar",
        "sql": """
            SELECT mes AS "Mês", SUM(entrada) AS "Entradas", SUM(saida) AS "Saídas"
            FROM paineis.movimentos
            WHERE empresa = {{empresa}}
            GROUP BY mes
            ORDER BY mes
        """,
        "ajustes": {"graph.dimensions": ["Mês"], "graph.metrics": ["Entradas", "Saídas"]},
        "posicao": {"row": 0, "col": 0, "size_x": 24, "size_y": 7},
    },
    {
        "nome": "Saídas por categoria",
        "tipo": "row",
        "sql": """
            SELECT categoria AS "Categoria", SUM(saida) AS "Saídas"
            FROM paineis.movimentos
            WHERE empresa = {{empresa}}
            GROUP BY categoria
            HAVING SUM(saida) > 0
            ORDER BY SUM(saida) DESC
        """,
        "ajustes": {"graph.dimensions": ["Categoria"], "graph.metrics": ["Saídas"]},
        "posicao": {"row": 7, "col": 0, "size_x": 14, "size_y": 7},
    },
    {
        "nome": "Situação das linhas do extrato",
        "tipo": "pie",
        "sql": """
            SELECT situacao AS "Situação", COUNT(*) AS "Linhas"
            FROM paineis.movimentos
            WHERE empresa = {{empresa}}
            GROUP BY situacao
            ORDER BY situacao
        """,
        "ajustes": {"pie.dimension": "Situação", "pie.metric": "Linhas"},
        "posicao": {"row": 7, "col": 14, "size_x": 10, "size_y": 7},
    },
]


class Metabase:
    def __init__(self, endereco: str) -> None:
        self.endereco = endereco.rstrip("/")
        self.sessao = ""

    def pedir(self, metodo: str, caminho: str, corpo: object = None) -> object:
        cabecalhos = {"Content-Type": "application/json"}
        if self.sessao:
            cabecalhos["X-Metabase-Session"] = self.sessao
        pedido = urllib.request.Request(
            self.endereco + caminho,
            method=metodo,
            headers=cabecalhos,
            data=None if corpo is None else json.dumps(corpo).encode(),
        )
        try:
            with urllib.request.urlopen(pedido, timeout=180) as resposta:
                texto = resposta.read()
        except urllib.error.HTTPError as erro:
            detalhe = erro.read()[:500].decode(errors="replace")
            raise RuntimeError(f"{metodo} {caminho} respondeu {erro.code}: {detalhe}") from erro
        return json.loads(texto) if texto else None


def entrar(metabase: Metabase, email: str, senha: str) -> None:
    """Na primeira vez cria o administrador; depois só entra com ele."""
    propriedades = metabase.pedir("GET", "/api/session/properties")
    if propriedades.get("has-user-setup"):
        sessao = metabase.pedir("POST", "/api/session", {"username": email, "password": senha})
    else:
        sessao = metabase.pedir(
            "POST",
            "/api/setup",
            {
                "token": propriedades["setup-token"],
                "user": {
                    "first_name": "Administrador",
                    "last_name": "Conciliador",
                    "email": email,
                    "password": senha,
                },
                "prefs": {
                    "site_name": "Conciliador",
                    "site_locale": "pt_BR",
                    "allow_tracking": False,
                },
            },
        )
        print("Administrador do Metabase criado.")
    metabase.sessao = sessao["id"]


def conexao_com_os_dados(metabase: Metabase, banco: str, senha: str) -> int:
    detalhes = {
        "host": "postgres",
        "port": 5432,
        "dbname": banco,
        "user": "metabase_leitura",
        "password": senha,
        "ssl": False,
        "schema-filters-type": "inclusion",
        "schema-filters-patterns": "paineis",
    }
    pedido = {"engine": "postgres", "name": NOME_DO_BANCO, "details": detalhes}
    for existente in metabase.pedir("GET", "/api/database")["data"]:
        if existente["name"] == NOME_DO_BANCO:
            # Atualiza: a senha pode ter mudado no .env.
            metabase.pedir("PUT", f"/api/database/{existente['id']}", pedido)
            return existente["id"]
    return metabase.pedir("POST", "/api/database", pedido)["id"]


def criar_grafico(metabase: Metabase, banco: int, grafico: dict) -> int:
    variavel = {
        "id": PARAMETRO,
        "name": PARAMETRO,
        "display-name": "Empresa",
        "type": "text",
        "required": True,
        # Valor usado só ao abrir o gráfico dentro do Metabase: nenhuma empresa.
        "default": "-",
    }
    consulta = {"query": grafico["sql"], "template-tags": {PARAMETRO: variavel}}
    cartao = metabase.pedir(
        "POST",
        "/api/card",
        {
            "name": grafico["nome"],
            "display": grafico["tipo"],
            "visualization_settings": grafico["ajustes"],
            "dataset_query": {"database": banco, "type": "native", "native": consulta},
        },
    )
    return cartao["id"]


def painel(metabase: Metabase, banco: int) -> int:
    """Acha o painel publicado ou cria um novo."""
    for existente in metabase.pedir("GET", "/api/dashboard"):
        if existente["name"] == NOME_DO_PAINEL:
            completo = metabase.pedir("GET", f"/api/dashboard/{existente['id']}")
            if completo.get("enable_embedding") and completo.get("dashcards"):
                return existente["id"]

    parametros = [{"id": PARAMETRO, "name": "Empresa", "slug": PARAMETRO, "type": "category"}]
    numero = metabase.pedir(
        "POST", "/api/dashboard", {"name": NOME_DO_PAINEL, "parameters": parametros}
    )["id"]

    quadros = []
    for ordem, grafico in enumerate(GRAFICOS, start=1):
        cartao = criar_grafico(metabase, banco, grafico)
        quadros.append(
            {
                "id": -ordem,  # negativo = quadro novo
                "card_id": cartao,
                "parameter_mappings": [
                    {
                        "parameter_id": PARAMETRO,
                        "card_id": cartao,
                        "target": ["variable", ["template-tag", PARAMETRO]],
                    }
                ],
                "visualization_settings": {},
                **grafico["posicao"],
            }
        )

    metabase.pedir(
        "PUT",
        f"/api/dashboard/{numero}",
        {
            "dashcards": quadros,
            "enable_embedding": True,
            # "locked": o valor só pode vir de dentro do link assinado pela API.
            "embedding_params": {PARAMETRO: "locked"},
        },
    )
    print("Painel criado.")
    return numero


def main() -> None:
    metabase = Metabase(os.environ["METABASE_URL"])
    for _ in range(60):
        try:
            metabase.pedir("GET", "/api/health")
            break
        except (RuntimeError, OSError):
            time.sleep(5)

    entrar(metabase, os.environ["METABASE_ADMIN_EMAIL"], os.environ["METABASE_ADMIN_SENHA"])
    banco = conexao_com_os_dados(
        metabase, os.environ["POSTGRES_DB"], os.environ["METABASE_LEITURA_SENHA"]
    )
    metabase.pedir("PUT", "/api/setting/enable-embedding-static", {"value": True})
    numero = painel(metabase, banco)

    arquivo = Path(os.environ["ARQUIVO_DO_PAINEL"])
    temporario = arquivo.with_suffix(".tmp")
    temporario.write_text(json.dumps({"painel": numero}), encoding="utf-8")
    temporario.chmod(0o644)
    temporario.replace(arquivo)
    print(f"Metabase pronto. Painel número {numero}.")


if __name__ == "__main__":
    main()
