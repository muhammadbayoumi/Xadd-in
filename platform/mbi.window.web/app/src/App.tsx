import { PageBody } from './body/PageBody';
import { Frame } from './frame/Frame';
import { SidePane } from './pane/SidePane';

// The three parts of the window. Each keeps what it shows, in its own folder.
export function App() {
  return <Frame body={<PageBody />} pane={<SidePane />} />;
}
