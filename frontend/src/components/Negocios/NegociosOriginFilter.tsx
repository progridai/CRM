import { NegociosMultiSelectFilter } from './NegociosMultiSelectFilter';

interface NegociosOriginFilterProps {
  options: string[];
  disparo?: boolean;
  selected: string[];
  onChange: (origins: string[]) => void;
}

export function NegociosOriginFilter({ options, selected, onChange, disparo = false }: NegociosOriginFilterProps) {
  return (
    <NegociosMultiSelectFilter
      options={options.map(origem => ({ value: origem, label: origem }))}
      selected={selected}
      onChange={onChange}
      label={disparo ? undefined : 'Origem'}
      ariaLabel={disparo ? 'Filtrar por estipulante' : 'Filtrar por origem'}
      title={disparo ? 'Estipulantes' : 'Origens'}
      emptyMessage={disparo ? 'Nenhum estipulante encontrado.' : 'Nenhuma origem encontrada.'}
      searchLabel={disparo ? 'Buscar estipulante' : 'Buscar origem'}
      allLabel={disparo ? 'Todos os estipulantes' : 'Todas'}
      selectedLabel={disparo ? 'selecionados' : 'selecionadas'}
      disparo={disparo}
    />
  );
}
