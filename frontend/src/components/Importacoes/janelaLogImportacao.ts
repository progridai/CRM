export function calcularJanelaLog(posicoes: number[], topo: number, altura: number, margem: number) {
  const total = posicoes.length - 1;
  if (!total) return { inicio: 0, fim: 0 };

  // Cada posição marca o início de uma linha. A última marca o fim da tabela.
  function indiceDaLinha(y: number) {
    let inicio = 0;
    let fim = total;
    while (inicio < fim) {
      const meio = Math.floor((inicio + fim + 1) / 2);
      if (posicoes[meio] <= y) inicio = meio;
      else fim = meio - 1;
    }
    return Math.min(inicio, total - 1);
  }

  const primeira = indiceDaLinha(topo);
  const ultima = indiceDaLinha(topo + altura);
  return { inicio: Math.max(0, primeira - margem), fim: Math.min(total, ultima + 1 + margem) };
}
