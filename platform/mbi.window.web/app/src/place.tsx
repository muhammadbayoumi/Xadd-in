import { Component } from 'react';
import type { ComponentType, ReactNode } from 'react';
import { flushSync } from 'react-dom';

// One part of the window that keeps what it shows and draws it again by itself, so that a message of one lane draws that lane
// alone. Gives the part, to be put on the page once, and show(change), which draws the change at once. What the part is given
// where it is put goes on to Draw, the same each time.
export function place<Shown extends object, Given extends object = object>(first: Shown, Draw: ComponentType<Shown & Given>) {
  let shown = first;
  let drawn = first;
  let part: Part | null = null;

  // It catches what fails while Draw draws: the part is then empty, the parts beside it stay, and the next show draws it again.
  // The change that failed is dropped then, or it would fail the next one too. It holds what is shown itself, since a store
  // that Draw subscribes to would lose its reader with the failure.
  class Part extends Component<Given, { failed: boolean }> {
    override state = { failed: false };

    static getDerivedStateFromError() {
      return { failed: true };
    }

    override componentDidMount() {
      part = this;
      this.keep();
    }

    override componentDidUpdate() {
      this.keep();
    }

    override componentDidCatch() {
      shown = drawn;
    }

    keep() {
      if (!this.state.failed) drawn = shown;
    }

    override componentWillUnmount() {
      part = null;
    }

    override render(): ReactNode {
      return this.state.failed ? null : <Draw {...this.props} {...shown} />;
    }
  }

  // Draws at once. Without flushSync React draws later, and the page has not changed yet when the message has been handled.
  function show(change: Partial<Shown>) {
    shown = { ...shown, ...change };
    flushSync(() => part?.setState({ failed: false }));
  }

  return [Part, show] as const;
}
