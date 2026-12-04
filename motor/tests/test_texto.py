from motor.texto import normalizar


def test_remove_acento_numero_pontuacao_e_ruido():
    assert normalizar("PIX REC MARIA S 123.456.789-00") == "MARIA S"
    assert normalizar("Recebimento cliente Maria Silva - NF 120") == "MARIA SILVA"
    assert normalizar("Energia elétrica") == "ENERGIA ELETRICA"


def test_texto_vazio():
    assert normalizar("") == ""
