const extensoesPorTipo: Record<string, string> = {
  'image/svg+xml': 'svg',
  'image/x-icon': 'ico',
  'image/vnd.microsoft.icon': 'ico',
};

function identificar(arquivo: File) {
  return JSON.stringify([arquivo.name, arquivo.type, arquivo.size]);
}

export function imagensDaAreaDeTransferencia(
  dados: Pick<DataTransfer, 'files' | 'items'>,
  nomesEmUso: Iterable<string>,
  data: Date,
): File[] {
  const imagens = Array.from(dados.files ?? []).filter((arquivo) => arquivo.type.startsWith('image/'));
  const representacoes = new Map<string, number>();
  for (const arquivo of imagens) {
    const chave = identificar(arquivo);
    representacoes.set(chave, (representacoes.get(chave) ?? 0) + 1);
  }

  for (const item of Array.from(dados.items ?? [])) {
    if (item.kind !== 'file' || !item.type.startsWith('image/')) continue;
    const arquivo = item.getAsFile();
    if (!arquivo) continue;
    const imagem = arquivo.type.startsWith('image/') ? arquivo
      : new File([arquivo], arquivo.name, { type: item.type, lastModified: arquivo.lastModified });
    const chave = identificar(imagem);
    const quantidade = representacoes.get(chave) ?? 0;
    if (quantidade > 0) representacoes.set(chave, quantidade - 1);
    else imagens.push(imagem);
  }

  const ocupados = new Set(Array.from(nomesEmUso, (nome) => nome.toLowerCase()));
  const doisDigitos = (valor: number) => String(valor).padStart(2, '0');
  const dia = [data.getFullYear(), data.getMonth() + 1, data.getDate()].map(doisDigitos).join('');
  const hora = [data.getHours(), data.getMinutes(), data.getSeconds()].map(doisDigitos).join('');

  return imagens.map((imagem) => {
    const generico = !imagem.name || /^image(?:\.[^.]+)?$/i.test(imagem.name);
    const ponto = imagem.name.lastIndexOf('.');
    const extensao = generico ? extensoesPorTipo[imagem.type] ?? imagem.type.slice('image/'.length)
      : ponto < 0 ? '' : imagem.name.slice(ponto + 1);
    const nomeBase = generico ? `print-${dia}-${hora}` : ponto < 0 ? imagem.name : imagem.name.slice(0, ponto);
    const sufixo = extensao ? `.${extensao}` : '';
    let nome = nomeBase + sufixo;
    for (let contador = 2; ocupados.has(nome.toLowerCase()); contador++) {
      nome = `${nomeBase}-${contador}${sufixo}`;
    }
    ocupados.add(nome.toLowerCase());
    return nome === imagem.name ? imagem : new File([imagem], nome, { type: imagem.type, lastModified: imagem.lastModified });
  });
}
