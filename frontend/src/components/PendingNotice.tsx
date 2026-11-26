import { Clock } from 'lucide-react';

interface PendingNoticeProps {
  title: string;
  description?: string;
}

export function PendingNotice({ title, description }: PendingNoticeProps) {
  return (
    <div className="rounded-[10px] border border-dashed border-[#18b1e0]/60 bg-[#f2f5f7] px-6 py-8 text-center">
      <div className="mx-auto mb-3 flex h-11 w-11 items-center justify-center rounded-full bg-[#10247a]/10 text-[#10247a]">
        <Clock className="h-5 w-5" />
      </div>
      <span className="inline-block rounded-full bg-[#18b1e0]/15 px-3 py-0.5 text-xs font-semibold uppercase tracking-wider text-[#0f1e65]">
        Pendiente de carga institucional
      </span>
      <h3 className="mt-2 text-lg font-semibold text-[#10247a]">{title}</h3>
      <p className="mx-auto mt-1 max-w-xl text-sm text-[#49596c]">
        {description ??
          'Esta sección se encuentra estructurada y lista para ser completada desde la base de datos institucional en una próxima etapa.'}
      </p>
    </div>
  );
}
