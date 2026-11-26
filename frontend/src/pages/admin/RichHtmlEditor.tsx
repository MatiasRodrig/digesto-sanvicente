import { useEffect, useRef, useState } from 'react';
import {
  Bold,
  Code,
  Eye,
  Heading2,
  Heading3,
  Italic,
  Link as LinkIcon,
  List,
  ListOrdered,
  Quote,
  RemoveFormatting,
  Underline,
} from 'lucide-react';

interface RichHtmlEditorProps {
  value: string;
  onChange: (html: string) => void;
  editorKey: string;
}

export function RichHtmlEditor({ value, onChange, editorKey }: RichHtmlEditorProps) {
  const [mode, setMode] = useState<'visual' | 'html' | 'preview'>('visual');
  const editableRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    if (mode === 'visual' && editableRef.current) {
      if (editableRef.current.innerHTML !== value) {
        editableRef.current.innerHTML = value || '';
      }
    }
    // Synchronize only on editorKey or tab switch back to visual
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [editorKey, mode]);

  const exec = (command: string, commandValue?: string) => {
    if (!editableRef.current) return;
    editableRef.current.focus();
    document.execCommand(command, false, commandValue);
    onChange(editableRef.current.innerHTML);
  };

  const insertLink = () => {
    const url = window.prompt('Ingresá la URL del enlace (ej. https://...):');
    if (!url) return;
    exec('createLink', url.trim());
  };

  return (
    <div className="overflow-hidden rounded-[8px] border border-[#e1e8ed] bg-white">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[#e1e8ed] bg-[#f2f5f7] px-3 py-2">
        {mode === 'visual' ? (
          <div className="flex flex-wrap items-center gap-1">
            <ToolbarBtn label="Título H2" onClick={() => exec('formatBlock', '<h2>')}>
              <Heading2 className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Subtítulo H3" onClick={() => exec('formatBlock', '<h3>')}>
              <Heading3 className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Negrita" onClick={() => exec('bold')}>
              <Bold className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Cursiva" onClick={() => exec('italic')}>
              <Italic className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Subrayado" onClick={() => exec('underline')}>
              <Underline className="h-4 w-4" />
            </ToolbarBtn>
            <span className="mx-1 h-4 w-px bg-[#e1e8ed]" />
            <ToolbarBtn label="Lista con viñetas" onClick={() => exec('insertUnorderedList')}>
              <List className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Lista numerada" onClick={() => exec('insertOrderedList')}>
              <ListOrdered className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Cita destacada" onClick={() => exec('formatBlock', '<blockquote>')}>
              <Quote className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Insertar enlace" onClick={insertLink}>
              <LinkIcon className="h-4 w-4" />
            </ToolbarBtn>
            <ToolbarBtn label="Limpiar formato" onClick={() => exec('removeFormat')}>
              <RemoveFormatting className="h-4 w-4" />
            </ToolbarBtn>
          </div>
        ) : (
          <div className="text-xs font-semibold uppercase tracking-wide text-[#49596c]">
            {mode === 'html' ? 'Código fuente HTML' : 'Vista previa institucional'}
          </div>
        )}

        <div className="flex items-center gap-1">
          <button
            type="button"
            onClick={() => setMode('visual')}
            className={`rounded px-2.5 py-1 text-xs font-bold uppercase ${
              mode === 'visual' ? 'bg-[#10247a] text-white' : 'text-[#49596c] hover:bg-white'
            }`}
          >
            Editor
          </button>
          <button
            type="button"
            onClick={() => setMode('preview')}
            className={`inline-flex items-center gap-1 rounded px-2.5 py-1 text-xs font-bold uppercase ${
              mode === 'preview' ? 'bg-[#10247a] text-white' : 'text-[#49596c] hover:bg-white'
            }`}
          >
            <Eye className="h-3.5 w-3.5" />
            Vista previa
          </button>
          <button
            type="button"
            onClick={() => setMode('html')}
            className={`inline-flex items-center gap-1 rounded px-2.5 py-1 text-xs font-bold uppercase ${
              mode === 'html' ? 'bg-[#10247a] text-white' : 'text-[#49596c] hover:bg-white'
            }`}
          >
            <Code className="h-3.5 w-3.5" />
            HTML
          </button>
        </div>
      </div>

      {mode === 'visual' && (
        <div
          ref={editableRef}
          contentEditable
          suppressContentEditableWarning
          onInput={(e) => onChange(e.currentTarget.innerHTML)}
          className="sv-rich-content min-h-[280px] max-h-[500px] overflow-y-auto p-4 focus:outline-none"
        />
      )}

      {mode === 'html' && (
        <textarea
          value={value}
          onChange={(e) => onChange(e.target.value)}
          rows={14}
          className="w-full bg-[#FAFBFC] p-4 font-mono text-xs text-[#0f1e65] focus:outline-none"
          placeholder="<p>Escribí aquí el contenido HTML de la sección...</p>"
        />
      )}

      {mode === 'preview' && (
        <div className="min-h-[280px] max-h-[500px] overflow-y-auto bg-white p-6">
          {value.trim() ? (
            <div className="sv-rich-content" dangerouslySetInnerHTML={{ __html: value }} />
          ) : (
            <p className="text-sm italic text-[#49596c]">Sin contenido cargado aún.</p>
          )}
        </div>
      )}
    </div>
  );
}

function ToolbarBtn({
  label,
  onClick,
  children,
}: {
  label: string;
  onClick: () => void;
  children: React.ReactNode;
}) {
  return (
    <button
      type="button"
      title={label}
      aria-label={label}
      onClick={onClick}
      className="rounded p-1.5 text-[#10247a] transition-colors hover:bg-white"
    >
      {children}
    </button>
  );
}
