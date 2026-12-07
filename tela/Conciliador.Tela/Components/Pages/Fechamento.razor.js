// Entrega ao navegador um arquivo que veio do servidor da tela.
export async function baixar(nome, fluxo) {
    const endereco = URL.createObjectURL(new Blob([await fluxo.arrayBuffer()]));
    const link = document.createElement("a");
    link.href = endereco;
    link.download = nome;
    link.click();
    URL.revokeObjectURL(endereco);
}
